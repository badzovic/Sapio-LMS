using Hangfire;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;

namespace SIA.Sapio_LMS.Services
{
    // Održava kolonu DODIJELJENI_TESTOVI.STATUS tako da
    // pokazuje kako je dodjela završila:
    //
    //   DODIJELJEN   - čeka polaganje / polaganje u toku /
    //                  čeka ocjenjivanje
    //   POLOZEN      - postoji položen pokušaj
    //   NIJE_POLOZEN - iskorišteni svi pokušaji, nije položio
    //   ISTEKAO      - rok prošao, nije položio
    //   PONISTENO    - ugašena bez pokušaja (postavlja se drugdje,
    //                  ovaj servis ga nikad ne mijenja)
    //
    // Status se ponovo izračunava iz pokušaja, pa je poziv
    // uvijek siguran (idempotentan).
    public class AssignmentStatusService
    {
        public const string Dodijeljen = "DODIJELJEN";
        public const string Polozen = "POLOZEN";
        public const string NijePolozen = "NIJE_POLOZEN";
        public const string Istekao = "ISTEKAO";
        public const string Ponisteno = "PONISTENO";

        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<AssignmentStatusService> _logger;

        public AssignmentStatusService(
            ApplicationDbContext dbContext,
            ILogger<AssignmentStatusService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        // Pravilo izračuna statusa.
        public static string IzracunajStatus(
            string? trenutniStatus,
            bool imaPolozen,
            bool imaNerijesen,
            int brojPokusaja,
            int dozvoljenoPokusaja,
            DateTime? rokZaPolaganje,
            DateTime now)
        {
            if (trenutniStatus == Ponisteno)
                return Ponisteno;

            if (imaPolozen)
                return Polozen;

            // Pokušaj u toku ili esej na ocjenjivanju:
            // ishod još nije poznat.
            if (imaNerijesen)
                return Dodijeljen;

            if (brojPokusaja > 0 &&
                brojPokusaja >= dozvoljenoPokusaja)
                return NijePolozen;

            if (rokZaPolaganje.HasValue &&
                rokZaPolaganje.Value < now)
                return Istekao;

            return Dodijeljen;
        }

        // Osvježava status jedne dodjele.
        // Ne poziva SaveChanges; to radi pozivalac.
        // Pokušaji moraju već biti snimljeni u bazu.
        public async Task OsvjeziStatusAsync(int? dodjelaId)
        {
            if (!dodjelaId.HasValue)
                return;

            var dodjela = await _dbContext.DODIJELJENI_TESTOVI
                .Include(x => x.TEST)
                .FirstOrDefaultAsync(x => x.ID == dodjelaId.Value);

            if (dodjela == null || dodjela.TEST == null)
                return;

            var pokusaji = await _dbContext.POLAGANJE_TESTA
                .AsNoTracking()
                .Where(x =>
                    x.DODIJELJENI_TEST_ID == dodjela.ID &&
                    x.STATUS != "CANCELLED")
                .Select(x => new { x.STATUS, x.IS_PASSED })
                .ToListAsync();

            var now = DateTime.Now;

            var noviStatus = IzracunajStatus(
                dodjela.STATUS,
                pokusaji.Any(x => x.IS_PASSED == "Y"),
                pokusaji.Any(x =>
                    x.STATUS == "IN_PROGRESS" ||
                    x.STATUS == "PENDING_REVIEW"),
                pokusaji.Count,
                dodjela.TEST.BROJ_POKUSAJA,
                dodjela.ROK_ZA_POLAGANJE,
                now);

            if (dodjela.STATUS != noviStatus)
            {
                dodjela.STATUS = noviStatus;
                dodjela.DATUM_IZMJENE = now;
            }
        }

        // Hangfire: osvježava sve otvorene dodjele.
        //
        // Hvata dodjele kojima je u međuvremenu istekao rok
        // (ISTEKAO), a pri prvom pokretanju i sve stare dodjele
        // koje su do sada imale samo status DODIJELJEN.
        [DisableConcurrentExecution(timeoutInSeconds: 60 * 30)]
        public async Task RunAsync()
        {
            var now = DateTime.Now;

            var dodjele = await _dbContext.DODIJELJENI_TESTOVI
                .Where(x =>
                    x.STATUS == null ||
                    x.STATUS == Dodijeljen)
                .Select(x => new
                {
                    Dodjela = x,
                    Dozvoljeno = x.TEST.BROJ_POKUSAJA,

                    BrojPokusaja = _dbContext.POLAGANJE_TESTA.Count(p =>
                        p.DODIJELJENI_TEST_ID == x.ID &&
                        p.STATUS != "CANCELLED"),

                    ImaPolozen = _dbContext.POLAGANJE_TESTA.Any(p =>
                        p.DODIJELJENI_TEST_ID == x.ID &&
                        p.STATUS != "CANCELLED" &&
                        p.IS_PASSED == "Y"),

                    ImaNerijesen = _dbContext.POLAGANJE_TESTA.Any(p =>
                        p.DODIJELJENI_TEST_ID == x.ID &&
                        (p.STATUS == "IN_PROGRESS" ||
                         p.STATUS == "PENDING_REVIEW"))
                })
                .ToListAsync();

            var brojIzmjena = 0;

            foreach (var d in dodjele)
            {
                var noviStatus = IzracunajStatus(
                    d.Dodjela.STATUS,
                    d.ImaPolozen,
                    d.ImaNerijesen,
                    d.BrojPokusaja,
                    d.Dozvoljeno,
                    d.Dodjela.ROK_ZA_POLAGANJE,
                    now);

                // NULL pretvaramo u DODIJELJEN radi čistoće podataka.
                if (d.Dodjela.STATUS != noviStatus)
                {
                    d.Dodjela.STATUS = noviStatus;
                    d.Dodjela.DATUM_IZMJENE = now;
                    brojIzmjena++;
                }
            }

            await _dbContext.SaveChangesAsync();

            _logger.LogInformation(
                "Hangfire: statusi dodjela osvježeni. Provjereno: {Ukupno}, izmijenjeno: {Izmjene}.",
                dodjele.Count,
                brojIzmjena);
        }
    }
}
