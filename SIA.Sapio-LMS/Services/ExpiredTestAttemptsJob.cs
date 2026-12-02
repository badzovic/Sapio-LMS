
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;

namespace SIA.Sapio_LMS.Services
{
    public class ExpiredTestAttemptsJob
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<ExpiredTestAttemptsJob> _logger;
        private readonly AssignmentStatusService _assignmentStatusService;

        public ExpiredTestAttemptsJob(
            ApplicationDbContext dbContext,
            ILogger<ExpiredTestAttemptsJob> logger,
            AssignmentStatusService assignmentStatusService)
        {
            _dbContext = dbContext;
            _logger = logger;
            _assignmentStatusService = assignmentStatusService;
        }

        public async Task RunAsync()
        {
            var now = DateTime.Now;

            // ================================================
            // 1. PRONALAZIMO ISTEKLA POLAGANJA
            // ================================================
            //
            // Obrađujemo samo pokušaje koji:
            // - još imaju status IN_PROGRESS
            // - imaju isteklo vrijeme
            //
            // ID-eve učitavamo unaprijed, ali svaki
            // pokušaj obrađujemo zasebnom transakcijom.
            // ================================================

            var isteklaPolaganja = await _dbContext.POLAGANJE_TESTA
                .AsNoTracking()
                .Where(x =>
                    x.STATUS == "IN_PROGRESS" &&
                    x.VRIJEME_ISTEKA <= now)
                .OrderBy(x => x.VRIJEME_ISTEKA)
                .Select(x => x.ID)
                .ToListAsync();

            if (isteklaPolaganja.Count == 0)
                return;

            int brojZakljucenih = 0;
            int brojGresaka = 0;

            foreach (var polaganjeId in isteklaPolaganja)
            {
                try
                {
                    // ========================================
                    // 2. TRANSAKCIJA
                    // ========================================
                    //
                    // Jedno polaganje mora biti završeno
                    // u cijelosti ili nikako.
                    //
                    // Isti red zaključavaju:
                    // - SaveAnswer()
                    // - Submit()
                    // - ovaj Hangfire job
                    // ========================================

                    await using var transaction =
                        await _dbContext.Database.BeginTransactionAsync();

                    var vrijemeObrade = DateTime.Now;

                    // ========================================
                    // 3. ZAKLJUČAVANJE POLAGANJA
                    // ========================================
                    //
                    // Uslovni UPDATE nad POLAGANJE_TESTA
                    // omogućava da samo jedan proces
                    // preuzme završavanje pokušaja.
                    //
                    // Zaključavanje traje do kraja
                    // transakcije.
                    // ========================================

                    var preuzetoPolaganje =
                        await _dbContext.POLAGANJE_TESTA
                            .Where(x =>
                                x.ID == polaganjeId &&
                                x.STATUS == "IN_PROGRESS" &&
                                x.VRIJEME_ISTEKA <= vrijemeObrade)
                            .ExecuteUpdateAsync(setters => setters
                                .SetProperty(
                                    x => x.DATUM_IZMJENE,
                                    vrijemeObrade));

                    if (preuzetoPolaganje != 1)
                    {
                        await transaction.RollbackAsync();
                        continue;
                    }

                    // ========================================
                    // 4. DOHVAT POLAGANJA I TESTA
                    // ========================================

                    var polaganje = await _dbContext.POLAGANJE_TESTA
                        .Include(x => x.Test)
                        .FirstOrDefaultAsync(x =>
                            x.ID == polaganjeId);

                    if (polaganje == null ||
                        polaganje.Test == null)
                    {
                        throw new InvalidOperationException(
                            $"Polaganje {polaganjeId} ili pripadajući test nije pronađen.");
                    }

                    // ========================================
                    // 5. PITANJA KONKRETNOG POLAGANJA
                    // ========================================

                    var pitanja = await _dbContext.POLAGANJE_PITANJA
                        .AsNoTracking()
                        .Include(x => x.TestPitanje)
                            .ThenInclude(x => x.TipPitanja)
                        .Where(x =>
                            x.POLAGANJE_TESTA_ID == polaganjeId)
                        .OrderBy(x => x.REDOSLIJED)
                        .ToListAsync();

                    // ========================================
                    // 6. DOZVOLJENE OPCIJE ODGOVORA
                    // ========================================

                    var polaganjeOdgovori = await (
                        from pp in _dbContext.POLAGANJE_PITANJA
                        join po in _dbContext.POLAGANJE_ODGOVORI
                            on pp.ID equals po.POLAGANJE_PITANJE_ID
                        where pp.POLAGANJE_TESTA_ID == polaganjeId
                        select po
                    )
                    .AsNoTracking()
                    .ToListAsync();

                    var testOdgovori = await (
                        from tp in _dbContext.TEST_PITANJA
                        join odg in _dbContext.TEST_PITANJE_ODGOVORI
                            on tp.ID equals odg.TEST_PITANJE_ID
                        where tp.TEST_ID == polaganje.TEST_ID
                        select odg
                    )
                    .AsNoTracking()
                    .ToListAsync();

                    // ========================================
                    // 7. UČITAVANJE AUTOSAVE ODGOVORA
                    // ========================================
                    //
                    // Ovo je najvažniji dio.
                    //
                    // Student je mogao:
                    // - izgubiti internet
                    // - zatvoriti browser
                    // - ugasiti računar
                    //
                    // Čitamo posljednje uspješno
                    // sačuvane odgovore iz baze.
                    // ========================================

                    var sacuvaniOdgovori =
                        await _dbContext.STUDENT_ODGOVORI
                            .Where(x =>
                                x.POLAGANJE_TESTA_ID == polaganjeId)
                            .ToListAsync();

                    decimal ostvareniBodovi = 0;
                    decimal maxBodovi = 0;

                    bool imaEsejskaPitanja = false;

                    // ========================================
                    // 8. OBRADA SVAKOG PITANJA
                    // ========================================

                    foreach (var pitanje in pitanja)
                    {
                        var testPitanje = pitanje.TestPitanje;

                        if (testPitanje == null)
                            continue;

                        maxBodovi += testPitanje.BODOVI;

                        var tip = (
                            testPitanje.TipPitanja?.SIFRA ?? ""
                        )
                        .Trim()
                        .ToUpperInvariant();

                        var parcijalnoBodovanje =
                            (testPitanje.PARCIJALNO_BODOVANJE ?? "N")
                                .Trim()
                                .ToUpperInvariant() == "Y";

                        // ====================================
                        // 9. ESEJSKO PITANJE
                        // ====================================
                        //
                        // Esej ostaje sačuvan u bazi,
                        // bez automatskog ocjenjivanja.
                        //
                        // Ako test sadrži esej,
                        // cijeli pokušaj ide na
                        // PENDING_REVIEW.
                        // ====================================

                        if (tip == "ESSAY")
                        {
                            imaEsejskaPitanja = true;
                            continue;
                        }

                        // ====================================
                        // 10. DOZVOLJENI ODGOVORI
                        // ====================================

                        var dozvoljeniIds = polaganjeOdgovori
                            .Where(x =>
                                x.POLAGANJE_PITANJE_ID == pitanje.ID)
                            .Select(x =>
                                x.TEST_PITANJE_ODGOVOR_ID)
                            .ToHashSet();

                        var odgovoriZaPitanje = testOdgovori
                            .Where(x =>
                                dozvoljeniIds.Contains(x.ID))
                            .ToList();

                        var tacniIds = odgovoriZaPitanje
                            .Where(x => x.IS_TACAN == "Y")
                            .Select(x => x.ID)
                            .ToList();

                        // ====================================
                        // 11. SAČUVANI ODGOVORI STUDENTA
                        // ====================================
                        //
                        // Uzimamo samo validne odgovore
                        // koji pripadaju ovom pitanju.
                        // ====================================

                        var sacuvaniZaPitanje = sacuvaniOdgovori
                            .Where(x =>
                                x.POLAGANJE_PITANJE_ID == pitanje.ID &&
                                x.TEST_PITANJE_ODGOVOR_ID.HasValue &&
                                dozvoljeniIds.Contains(
                                    x.TEST_PITANJE_ODGOVOR_ID.Value))
                            .ToList();

                        var odabraniIds = sacuvaniZaPitanje
                            .Select(x =>
                                x.TEST_PITANJE_ODGOVOR_ID!.Value)
                            .Distinct()
                            .ToList();

                        decimal bodoviZaPitanje = 0;

                        // ====================================
                        // 12. SINGLE CHOICE
                        // ====================================

                        if (tip == "SINGLE_CHOICE" ||
                            tip == "SINGLE")
                        {
                            var isCorrect =
                                odabraniIds.Count == 1 &&
                                tacniIds.Count == 1 &&
                                odabraniIds.First() ==
                                tacniIds.First();

                            if (isCorrect)
                            {
                                bodoviZaPitanje =
                                    testPitanje.BODOVI;
                            }
                        }

                        // ====================================
                        // 13. MULTIPLE CHOICE
                        // ====================================

                        else if (tip == "MULTIPLE_CHOICE" ||
                                 tip == "MULTIPLE")
                        {
                            if (!parcijalnoBodovanje)
                            {
                                var sveTacno =
                                    odabraniIds.Count > 0 &&
                                    odabraniIds
                                        .OrderBy(x => x)
                                        .SequenceEqual(
                                            tacniIds.OrderBy(x => x));

                                if (sveTacno)
                                {
                                    bodoviZaPitanje =
                                        testPitanje.BODOVI;
                                }
                            }
                            else
                            {
                                foreach (var odgovorId in odabraniIds)
                                {
                                    var odgovor = odgovoriZaPitanje
                                        .FirstOrDefault(x =>
                                            x.ID == odgovorId);

                                    if (odgovor == null)
                                        continue;

                                    if (odgovor.IS_TACAN == "Y")
                                    {
                                        bodoviZaPitanje +=
                                            odgovor.BODOVI ?? 0;
                                    }
                                    else
                                    {
                                        bodoviZaPitanje -=
                                            odgovor.NEGATIVNI_BODOVI ?? 0;
                                    }
                                }

                                if (bodoviZaPitanje < 0)
                                    bodoviZaPitanje = 0;

                                if (bodoviZaPitanje > testPitanje.BODOVI)
                                {
                                    bodoviZaPitanje =
                                        testPitanje.BODOVI;
                                }
                            }
                        }

                        // ====================================
                        // 14. UPIS BODOVA U SAČUVANE REDOVE
                        // ====================================
                        //
                        // Ne brišemo odgovore.
                        // Ne mijenjamo izbor studenta.
                        //
                        // Samo dodajemo rezultate
                        // bodovanja u postojeće redove.
                        // ====================================

                        foreach (var studentOdgovor in sacuvaniZaPitanje)
                        {
                            var odgovorId =
                                studentOdgovor.TEST_PITANJE_ODGOVOR_ID!.Value;

                            var odgovor = odgovoriZaPitanje
                                .FirstOrDefault(x =>
                                    x.ID == odgovorId);

                            var isTacan =
                                tacniIds.Contains(odgovorId);

                            decimal? bodoviZaOdgovor = null;

                            if (tip == "MULTIPLE_CHOICE" ||
                                tip == "MULTIPLE")
                            {
                                if (parcijalnoBodovanje &&
                                    odgovor != null)
                                {
                                    bodoviZaOdgovor =
                                        odgovor.IS_TACAN == "Y"
                                            ? odgovor.BODOVI
                                            : -(odgovor.NEGATIVNI_BODOVI ?? 0);
                                }
                            }
                            else if (tip == "SINGLE_CHOICE" ||
                                     tip == "SINGLE")
                            {
                                bodoviZaOdgovor = isTacan
                                    ? testPitanje.BODOVI
                                    : 0;
                            }

                            studentOdgovor.IS_TACAN =
                                isTacan ? "Y" : "N";

                            studentOdgovor.OSTVARENI_BODOVI =
                                bodoviZaOdgovor;
                        }

                        ostvareniBodovi += bodoviZaPitanje;
                    }

                    // ========================================
                    // 15. IZRAČUN PROCENTA
                    // ========================================

                    var procenat = maxBodovi > 0
                        ? Math.Round(
                            (ostvareniBodovi / maxBodovi) * 100,
                            2)
                        : 0;

                    // ========================================
                    // 16. ZAVRŠETAK POLAGANJA
                    // ========================================

                    polaganje.DATUM_ZAVRSETKA = vrijemeObrade;
                    polaganje.DATUM_IZMJENE = vrijemeObrade;

                    polaganje.OSTVARENI_BODOVI = ostvareniBodovi;
                    polaganje.MAX_BODOVI = maxBodovi;

                    // Hangfire automatski završava pokušaj.
                    polaganje.AUTO_SUBMITTED = "Y";

                    // ========================================
                    // 17. STATUS I REZULTAT
                    // ========================================

                    if (imaEsejskaPitanja)
                    {
                        // Esejska pitanja čekaju instruktora.

                        polaganje.STATUS = "PENDING_REVIEW";

                        polaganje.PROCENAT = null;
                        polaganje.IS_PASSED = null;
                    }
                    else
                    {
                        // Test bez eseja odmah dobija
                        // konačan automatski rezultat.

                        polaganje.STATUS = "TIME_EXPIRED";

                        polaganje.PROCENAT = procenat;

                        polaganje.IS_PASSED =
                            procenat >=
                            polaganje.Test.MIN_PROCENAT_PROLAZA
                                ? "Y"
                                : "N";
                    }

                    // ========================================
                    // 18. SNIMANJE I POTVRDA TRANSAKCIJE
                    // ========================================

                    await _dbContext.SaveChangesAsync();

                    // Status dodjele u istoj transakciji.
                    await _assignmentStatusService
                        .OsvjeziStatusAsync(polaganje.DODIJELJENI_TEST_ID);

                    await _dbContext.SaveChangesAsync();

                    await transaction.CommitAsync();

                    brojZakljucenih++;

                    _logger.LogInformation(
                        "Hangfire: Polaganje {PolaganjeId} završeno. " +
                        "Status: {Status}, sačuvanih odgovora: {BrojOdgovora}.",
                        polaganjeId,
                        polaganje.STATUS,
                        sacuvaniOdgovori.Count);
                }
                catch (Exception ex)
                {
                    brojGresaka++;

                    _logger.LogError(
                        ex,
                        "Hangfire: Greška pri završavanju polaganja {PolaganjeId}.",
                        polaganjeId);
                }
                finally
                {
                    // DbContext se koristi za više polaganja.
                    // Čistimo praćene entitete između obrada.

                    _dbContext.ChangeTracker.Clear();
                }
            }

            // ================================================
            // 19. ZAVRŠNI LOG
            // ================================================

            _logger.LogInformation(
                "Hangfire: Obrada isteklih polaganja završena. " +
                "Zaključeno: {Zakljuceno}, greške: {Greske}.",
                brojZakljucenih,
                brojGresaka);
        }
    }
}
