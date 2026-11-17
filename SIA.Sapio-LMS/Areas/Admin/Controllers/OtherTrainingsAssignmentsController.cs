
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Entities;
using SIA.Sapio_LMS.Models;
using SIA.Sapio_LMS.Services;
using System.Data;
using System.Security.Claims;

namespace SIA.Sapio_LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class OtherTrainingsAssignmentsController : BaseAdminController
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly UserOtherTrainingsService _otherTrainingsService;
        private readonly UserTrainingMatrixService _v3MatrixService;
        private readonly ILogger<OtherTrainingsAssignmentsController> _logger;

        public OtherTrainingsAssignmentsController(ApplicationDbContext dbContext, UserOtherTrainingsService otherTrainingsService, UserTrainingMatrixService v3MatrixService, ILogger<OtherTrainingsAssignmentsController> logger)
        {
            _dbContext = dbContext;
            _otherTrainingsService = otherTrainingsService;
            _v3MatrixService = v3MatrixService;
            _logger = logger;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignFromOther(string userId, int predmetId)
        {
            IActionResult Nazad() => RedirectToAction(
                "Details",
                "InternalUsersManagement",
                new { area = "Admin", userId });

            if (string.IsNullOrWhiteSpace(userId) || predmetId <= 0)
                return BadRequest("Neispravni podaci za dodjelu testa.");

            var identityUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(identityUserId))
                return Forbid();

            try
            {
                // =====================================================
                // 1. AKTIVNI LMS KORISNIK
                // =====================================================

                var korisnik = await _dbContext.KORISNICI
                    .AsNoTracking()
                    .Where(x =>
                        x.USER_ID == userId &&
                        x.AKTIVAN == "Y")
                    .Select(x => new
                    {
                        x.ID,
                        x.TIP_KORISNIKA_ID,
                        x.ACCESS_KEY
                    })
                    .FirstOrDefaultAsync();

                if (korisnik == null)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Aktivni LMS korisnik nije pronađen.";

                    return Nazad();
                }

                // =====================================================
                // 2. V3 MATRICA - SAMO ZA PROVJERU PRIPADNOSTI
                // =====================================================
                //
                // Kod internog korisnika moramo utvrditi da predmet
                // zaista ne pripada njegovoj primarnoj V3 matrici.
                //
                // V3 podaci NE određuju važenje Ostalih polaganja.
                //
                // API poziv radimo PRIJE SQL transakcije.
                // =====================================================

                UserTrainingMatrixVM? v3Matrix = null;

                if (korisnik.TIP_KORISNIKA_ID == 1)
                {
                    if (!korisnik.ACCESS_KEY.HasValue ||
                        korisnik.ACCESS_KEY.Value <= 0)
                    {
                        TempData["OtherTrainingErrorMessage"] =
                            "Korisniku nedostaje ACCESS_KEY potreban " +
                            "za provjeru primarne V3 matrice.";

                        return Nazad();
                    }

                    v3Matrix = await _v3MatrixService
                        .GetForRadnikAsync(korisnik.ACCESS_KEY.Value);

                    if (v3Matrix == null)
                    {
                        TempData["OtherTrainingErrorMessage"] =
                            "Nije moguće učitati primarnu V3 matricu. " +
                            "Dodjela nije izvršena radi zaštite " +
                            "od pogrešne dodjele.";

                        return Nazad();
                    }

                    if (v3Matrix.Predmeti.Any(x =>
                        x.PredmetId == predmetId))
                    {
                        TempData["OtherTrainingErrorMessage"] =
                            "Predmet pripada primarnoj V3 matrici. " +
                            "Test dodijelite iz V3 matrice.";

                        return Nazad();
                    }
                }

                // =====================================================
                // 3. PROVJERA OSTALIH POLAGANJA
                // =====================================================
                //
                // Servis već zna:
                // - da li predmet pripada Ostalim polaganjima
                // - važenje prethodne uspješne obuke
                // - treba li STICANJE ili OBNOVA
                // - postoji li aktivna dodjela
                // - postoji li neriješeno polaganje
                // - postoji li odgovarajući validan test
                // =====================================================

                var matrica = await _otherTrainingsService
                    .GetForKorisnikAsync(korisnik.ID, v3Matrix);

                var item = matrica.Predmeti
                    .FirstOrDefault(x => x.PredmetId == predmetId);

                if (item == null)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Predmet nije pronađen u Ostalim polaganjima " +
                        "ili pripada V3/Custom matrici.";

                    return Nazad();
                }

                if (!item.PrikaziDugmeDodjele ||
                    string.IsNullOrWhiteSpace(item.PreporucenaKlasaTesta))
                {
                    TempData["OtherTrainingErrorMessage"] =
                        item.RazlogNemoguceDodjele ??
                        "Trenutno nije potrebna ili dozvoljena " +
                        "nova dodjela testa.";

                    return Nazad();
                }

                if (!item.MozeRucnaDodjela)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        item.RazlogNemoguceDodjele ??
                        "Nisu ispunjeni svi uslovi za dodjelu.";

                    return Nazad();
                }

                // =====================================================
                // 4. TRANSAKCIJA
                // =====================================================
                //
                // Poslovne provjere ponavljamo unutar transakcije.
                // Ne vjerujemo stanju koje je ranije prikazano u viewu.
                // =====================================================

                await using var transakcija =
                    await _dbContext.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                var now = DateTime.Now;

                // =====================================================
                // 5. PONOVNA PROVJERA KORISNIKA I CUSTOM MATRICE
                // =====================================================

                // =====================================================
                // 5. PONOVNA PROVJERA KORISNIKA I PRIPADNOSTI MATRICI
                // =====================================================

                // Provjera da li je korisnik i dalje aktivan.
                var korisnikAktivan = await _dbContext.KORISNICI
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.ID == korisnik.ID &&
                        x.AKTIVAN == "Y");

                if (!korisnikAktivan)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Korisnik više nije aktivan.";

                    return Nazad();
                }

                // Provjera da predmet nije u aktivnoj Custom matrici.
                var uCustomMatrici = await _dbContext.KORISNIK_PREDMETI
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.KORISNIK_ID == korisnik.ID &&
                        x.PREDMET_ID == predmetId &&
                        x.AKTIVNO == "Y");

                if (uCustomMatrici)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Predmet pripada aktivnoj Custom matrici. " +
                        "Dodjelu izvršite iz Custom matrice.";

                    return Nazad();
                }

                // =====================================================
                // NOVO: PROVJERA AKTIVNE OSTALE MATRICE
                // =====================================================

                // Predmet mora i dalje biti aktivan u Ostaloj matrici.
                // Ako je administrator prethodno uklonio predmet,
                // dodjela iz ovog modula nije dozvoljena.

                var uAktivnojOstalojMatrici =
                    await _dbContext.OSTALE_OBUKE_MATRICA
                        .AsNoTracking()
                        .AnyAsync(x =>
                            x.KORISNIK_ID == korisnik.ID &&
                            x.PREDMET_ID == predmetId &&
                            x.AKTIVNO == "Y");

                if (!uAktivnojOstalojMatrici)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Predmet više nije aktivan u Ostaloj matrici. " +
                        "Dodjela nije izvršena. Osvježite profil korisnika.";

                    return Nazad();
                }

                // =====================================================
                // 6. PREDMET I TRAJANJE OBUKE
                // =====================================================

                var predmet = await _dbContext.PREDMETI
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.ID == predmetId &&
                        x.AKTIVNO == "Y");

                if (predmet == null)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Predmet nije pronađen ili nije aktivan.";

                    return Nazad();
                }

                var trajanjeMjeseci = await _dbContext.TRAJANJE_OBUKE
                    .AsNoTracking()
                    .Where(x => x.ID == predmet.TRAJANJE_OBUKE_ID)
                    .Select(x => (int?)x.VRIJEDNOST_MJ)
                    .FirstOrDefaultAsync();

                if (!trajanjeMjeseci.HasValue ||
                    trajanjeMjeseci.Value < 0)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        $"Za predmet '{predmet.NAZIV}' nije " +
                        "definisano validno trajanje obuke.";

                    return Nazad();
                }

                // =====================================================
                // 7. PONOVNI IZRAČUN STATUSA OBUKE
                // =====================================================
                //
                // Posljednje uspješno završeno LMS polaganje
                // predstavlja osnovu za datum važenja.
                //
                // Ako nikada nije položio: STICANJE.
                // Ako ističe za 0-60 dana: OBNOVA.
                // Ako je isteklo: STICANJE.
                // Ako važi duže od 60 dana: bez dodjele.
                // =====================================================

                var posljednjeUspjesno = await _dbContext.POLAGANJE_TESTA
                    .AsNoTracking()
                    .Where(x =>
                        x.KORISNIK_ID == korisnik.ID &&
                        x.Test.PREDMET_ID == predmetId &&
                        x.IS_PASSED == "Y" &&
                        x.STATUS != "CANCELLED" &&
                        x.DATUM_ZAVRSETKA.HasValue)
                    .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                    .ThenByDescending(x => x.ID)
                    .Select(x => x.DATUM_ZAVRSETKA)
                    .FirstOrDefaultAsync();

                var polozenBezDatuma = await _dbContext.POLAGANJE_TESTA
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.KORISNIK_ID == korisnik.ID &&
                        x.Test.PREDMET_ID == predmetId &&
                        x.IS_PASSED == "Y" &&
                        x.STATUS != "CANCELLED" &&
                        !x.DATUM_ZAVRSETKA.HasValue);

                if (polozenBezDatuma)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Postoji položen test bez datuma završetka. " +
                        "Potrebno je provjeriti LMS evidenciju.";

                    return Nazad();
                }

                string klasaSifra;
                DateTime? datumVaziDo = null;

                if (!posljednjeUspjesno.HasValue)
                {
                    klasaSifra = "STICANJE";
                }
                else if (trajanjeMjeseci.Value == 0)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Obuka ima neograničeno važenje. " +
                        "Nova dodjela nije potrebna.";

                    return Nazad();
                }
                else
                {
                    datumVaziDo = posljednjeUspjesno.Value.Date
                        .AddMonths(trajanjeMjeseci.Value);

                    var danaDoIsteka =
                        (datumVaziDo.Value.Date - now.Date).Days;

                    if (danaDoIsteka > 60)
                    {
                        TempData["OtherTrainingErrorMessage"] =
                            "Obuka važi duže od 60 dana. " +
                            "Nova dodjela nije potrebna.";

                        return Nazad();
                    }

                    klasaSifra = danaDoIsteka < 0
                        ? "STICANJE"
                        : "OBNOVA";
                }

                // Provjera da se status nije promijenio od učitavanja.

                if (klasaSifra != item.PreporucenaKlasaTesta)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Status obuke se promijenio. " +
                        "Osvježite profil korisnika.";

                    return Nazad();
                }

                // =====================================================
                // 8. PRETHODNE DODJELE SVIH TESTOVA ISTOG PREDMETA
                // =====================================================

                var prethodneDodjele = await _dbContext.DODIJELJENI_TESTOVI
                    .Where(x =>
                        x.KORISNIK_ID == korisnik.ID &&
                        x.TEST.PREDMET_ID == predmetId)
                    .OrderByDescending(x => x.DATUM_DODJELE)
                    .ThenByDescending(x => x.ID)
                    .ToListAsync();

                var imaAktivnuDodjelu = prethodneDodjele.Any(x =>
                    x.AKTIVNO == "Y" &&
                    (
                        !x.ROK_ZA_POLAGANJE.HasValue ||
                        x.ROK_ZA_POLAGANJE.Value >= now
                    ));

                if (imaAktivnuDodjelu)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Korisnik već ima aktivnu dodjelu testa " +
                        "za ovaj predmet kojoj rok još traje.";

                    return Nazad();
                }

                // =====================================================
                // 9. NERIJEŠENA POLAGANJA
                // =====================================================

                var imaNerijesenoPolaganje =
                    await _dbContext.POLAGANJE_TESTA
                        .AsNoTracking()
                        .AnyAsync(x =>
                            x.KORISNIK_ID == korisnik.ID &&
                            x.Test.PREDMET_ID == predmetId &&
                            (
                                (x.STATUS == "IN_PROGRESS" &&
                                 x.VRIJEME_ISTEKA >= now) ||
                                x.STATUS == "PENDING_REVIEW"
                            ));

                if (imaNerijesenoPolaganje)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Korisnik ima polaganje u toku ili " +
                        "pokušaj koji čeka ocjenjivanje.";

                    return Nazad();
                }

                // =====================================================
                // 10. PRONALAZAK ODGOVARAJUĆE KLASE TESTA
                // =====================================================

                var klasaId = await _dbContext.TEST_KLASE
                    .AsNoTracking()
                    .Where(x =>
                        x.SIFRA == klasaSifra &&
                        x.AKTIVNO == "Y")
                    .Select(x => (int?)x.ID)
                    .FirstOrDefaultAsync();

                if (!klasaId.HasValue)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        $"Klasa testa {klasaSifra} ne postoji " +
                        "ili nije aktivna.";

                    return Nazad();
                }

                // =====================================================
                // 11. VALIDNI TESTOVI ODGOVARAJUĆE KLASE
                // =====================================================

                var testIds = await _dbContext.TESTOVI
                    .AsNoTracking()
                    .Where(x =>
                        x.PREDMET_ID == predmetId &&
                        x.TEST_KLASA_ID == klasaId.Value &&
                        x.AKTIVNO == "Y" &&
                        x.STATUS == "ACTIVE" &&
                        x.DATUM_OD <= now &&
                        x.DATUM_DO >= now)
                    .Select(x => x.ID)
                    .ToListAsync();

                if (testIds.Count == 0)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        $"Za predmet '{predmet.NAZIV}' trenutno " +
                        $"ne postoji aktivan i validan test " +
                        $"klase {klasaSifra}.";

                    return Nazad();
                }

                // Nasumično biramo jedan validan test.

                var testId = testIds[
                    Random.Shared.Next(testIds.Count)];

                // =====================================================
                // 12. ROK ZA POLAGANJE
                // =====================================================
                //
                // OBNOVA: do kraja datuma važenja obuke.
                // STICANJE: jedan mjesec od dana dodjele.
                // =====================================================

                DateTime rokZaPolaganje;

                if (klasaSifra == "OBNOVA" &&
                    datumVaziDo.HasValue)
                {
                    rokZaPolaganje = datumVaziDo.Value.Date
                        .AddDays(1)
                        .AddSeconds(-1);
                }
                else
                {
                    rokZaPolaganje = now.AddMonths(1);
                }

                if (rokZaPolaganje <= now)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        "Nije moguće odrediti validan rok za polaganje.";

                    return Nazad();
                }

                // =====================================================
                // 13. DEAKTIVACIJA ISTEKLIH DODJELA
                // =====================================================
                //
                // Ne brišemo historiju.
                // Ne mijenjamo stare rokove ni pokušaje.
                // =====================================================

                var ponovnaDodjela = prethodneDodjele.Count > 0;

                foreach (var staraDodjela in prethodneDodjele.Where(x =>
                    x.AKTIVNO == "Y" &&
                    x.ROK_ZA_POLAGANJE.HasValue &&
                    x.ROK_ZA_POLAGANJE.Value < now))
                {
                    staraDodjela.AKTIVNO = "N";
                    staraDodjela.DATUM_IZMJENE = now;
                }

                // =====================================================
                // 14. KREIRANJE NOVE RUČNE DODJELE
                // =====================================================

                var novaDodjela = new DodijeljeniTest
                {
                    TEST_ID = testId,
                    KORISNIK_ID = korisnik.ID,
                    DODIJELIO_USER_ID = identityUserId,

                    DATUM_DODJELE = now,
                    ROK_ZA_POLAGANJE = rokZaPolaganje,

                    STATUS = "DODIJELJEN",
                    AKTIVNO = "Y",
                    AUTO_DODJELA = "N",

                    TEST_KLASA_ID = klasaId.Value,
                    RAZLOG_DODJELE = "RUCNA_DODJELA_OSTALA",

                    NAPOMENA = ponovnaDodjela
                        ? $"Ponovna ručna dodjela iz Ostalih polaganja ({klasaSifra})."
                        : $"Ručna dodjela iz Ostalih polaganja ({klasaSifra})."
                };

                _dbContext.DODIJELJENI_TESTOVI.Add(novaDodjela);

                // =====================================================
                // 15. SNIMANJE
                // =====================================================

                await _dbContext.SaveChangesAsync();
                await transakcija.CommitAsync();

                TempData["OtherTrainingSuccessMessage"] =
                    ponovnaDodjela
                        ? $"Uspješno ponovo dodijeljen test klase {klasaSifra} " +
                          $"za predmet '{predmet.NAZIV}'."
                        : $"Uspješno dodijeljen test klase {klasaSifra} " +
                          $"za predmet '{predmet.NAZIV}'.";

                return Nazad();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Greška kod ručne dodjele iz Ostalih polaganja. UserId={UserId}, PredmetId={PredmetId}",
                    userId,
                    predmetId);

                TempData["OtherTrainingErrorMessage"] =
                    "Došlo je do greške prilikom dodjele testa. " +
                    "Dodjela nije potvrđena. Provjerite evidenciju " +
                    "prije ponovnog pokušaja.";

                return Nazad();
            }
        }
    }
}
