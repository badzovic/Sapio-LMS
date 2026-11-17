
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Entities;
using SIA.Sapio_LMS.Services;
using System.Data;
using System.Security.Claims;

namespace SIA.Sapio_LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class MatrixTestAssignmentsController : BaseAdminController
    {
        private readonly ApplicationDbContext _db;
        private readonly UserTrainingMatrixService _matrixService;

        public MatrixTestAssignmentsController(
            ApplicationDbContext db,
            UserTrainingMatrixService matrixService)
        {
            _db = db;
            _matrixService = matrixService;
        }

        // ============================================================
        // RUČNA DODJELA TESTA IZ V3 MATRICE
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignFromV3(
            string userId,
            int predmetId)
        {
            IActionResult Nazad() => RedirectToAction(
                "Details",
                "InternalUsersManagement",
                new { area = "Admin", userId });

            if (string.IsNullOrWhiteSpace(userId) || predmetId <= 0)
            {
                return BadRequest("Neispravni podaci za dodjelu testa.");
            }

            // ========================================================
            // 1. PROVJERA INTERNOG KORISNIKA
            // ========================================================

            var korisnik = await _db.KORISNICI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.USER_ID == userId &&
                    x.AKTIVAN == "Y" &&
                    x.TIP_KORISNIKA_ID == 1);

            if (korisnik == null || !korisnik.ACCESS_KEY.HasValue)
            {
                TempData["ErrorMessage"] =
                    "Aktivni interni korisnik nije pronađen " +
                    "ili nije povezan sa V3 sistemom.";

                return Nazad();
            }

            // ========================================================
            // 2. PONOVNA PROVJERA V3 MATRICE
            // ========================================================
            //
            // Ne vjerujemo podacima iz forme.
            // Ponovo dohvatamo trenutno V3 stanje i provjeravamo
            // pripada li predmet matrici ovog korisnika.
            //
            // Preporučena klasa zavisi ISKLJUČIVO od V3 podataka.
            // ========================================================

            var matrica = await _matrixService
                .GetForRadnikAsync(korisnik.ACCESS_KEY.Value);

            var predmetMatrice = matrica?.Predmeti
                .FirstOrDefault(x => x.PredmetId == predmetId);

            if (predmetMatrice == null)
            {
                TempData["ErrorMessage"] =
                    "Predmet nije pronađen u V3 matrici korisnika.";

                return Nazad();
            }

            if (!predmetMatrice.PrikaziDugmeDodjele ||
                string.IsNullOrWhiteSpace(
                    predmetMatrice.PreporucenaKlasaTesta))
            {
                TempData["ErrorMessage"] =
                    predmetMatrice.RazlogNemoguceDodjele
                    ?? "Prema trenutnom stanju obuke, " +
                       "nova dodjela nije dozvoljena.";

                return Nazad();
            }

            var klasaSifra = predmetMatrice.PreporucenaKlasaTesta;
            var now = DateTime.Now;

            // ========================================================
            // 3. TRANSAKCIJA ZA RUČNU DODJELU
            // ========================================================

            await using var transakcija = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable);

            // ========================================================
            // 4. PROVJERA AKTIVNOSTI PREDMETA
            // ========================================================

            var predmetAktivan = await _db.PREDMETI
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ID == predmetId &&
                    x.AKTIVNO == "Y" &&
                    x.V3_ID_OBUKE.HasValue);

            if (!predmetAktivan)
            {
                TempData["ErrorMessage"] =
                    "Predmet nije aktivan ili nije povezan sa V3.";

                return Nazad();
            }

            // ========================================================
            // 5. SVE PRETHODNE DODJELE ZA PREDMET
            // ========================================================
            //
            // Provjeravamo dodjele svih testova istog predmeta,
            // bez obzira na klasu i način dodjele.
            //
            // Ne ograničavamo provjeru na jedan TEST_ID.
            // ========================================================

            var prethodneDodjele = await _db.DODIJELJENI_TESTOVI
                .Where(x =>
                    x.KORISNIK_ID == korisnik.ID &&
                    x.TEST.PREDMET_ID == predmetId)
                .OrderByDescending(x => x.DATUM_DODJELE)
                .ThenByDescending(x => x.ID)
                .ToListAsync();

            // ========================================================
            // 6. POSTOJI LI VAŽEĆA DODJELA?
            // ========================================================
            //
            // Ako je test već dodijeljen i rok za polaganje traje,
            // novu dodjelu NE dozvoljavamo.
            //
            // Ako je rok istekao, administrator smije pokušati
            // novu ručnu dodjelu.
            // ========================================================

            var postojiVazecaDodjela = prethodneDodjele.Any(x =>
                x.AKTIVNO == "Y" &&
                (
                    !x.ROK_ZA_POLAGANJE.HasValue ||
                    x.ROK_ZA_POLAGANJE.Value >= now
                ));

            if (postojiVazecaDodjela)
            {
                TempData["ErrorMessage"] =
                    "Korisnik već ima aktivnu dodjelu testa " +
                    "za ovaj predmet i rok za polaganje još traje.";

                return Nazad();
            }

            // ========================================================
            // 7. PROVJERA NERIJEŠENIH POLAGANJA
            // ========================================================
            //
            // Ne dozvoljavamo novu dodjelu ako korisnik:
            //
            // - trenutno polaže test
            // - ima pokušaj koji čeka ocjenjivanje
            //
            // Provjera uključuje sve testove istog predmeta.
            // ========================================================

            var nerijesenoPolaganje = await _db.POLAGANJE_TESTA
                .AsNoTracking()
                .AnyAsync(x =>
                    x.KORISNIK_ID == korisnik.ID &&
                    x.Test.PREDMET_ID == predmetId &&
                    (
                        (
                            x.STATUS == "IN_PROGRESS" &&
                            x.VRIJEME_ISTEKA >= now
                        ) ||
                        x.STATUS == "PENDING_REVIEW"
                    ));

            if (nerijesenoPolaganje)
            {
                TempData["ErrorMessage"] =
                    "Korisnik ima polaganje u toku ili pokušaj " +
                    "koji čeka ocjenjivanje. " +
                    "Nova dodjela trenutno nije dozvoljena.";

                return Nazad();
            }

            // ========================================================
            // 8. PRONALAZAK KLASE TESTA
            // ========================================================
            //
            // Klasa je već određena na osnovu V3 statusa:
            //
            // STICANJE:
            //   - nema V3 evidencije
            //   - V3 obuka je istekla
            //
            // OBNOVA:
            //   - V3 obuka ističe u narednih 60 dana
            // ========================================================

            var klasaId = await _db.TEST_KLASE
                .AsNoTracking()
                .Where(x =>
                    x.SIFRA == klasaSifra &&
                    x.AKTIVNO == "Y")
                .Select(x => (int?)x.ID)
                .FirstOrDefaultAsync();

            if (!klasaId.HasValue)
            {
                TempData["ErrorMessage"] =
                    $"Klasa testa {klasaSifra} nije pronađena " +
                    "ili trenutno nije aktivna.";

                return Nazad();
            }

            // ========================================================
            // 9. PRONALAZAK VALIDNIH TESTOVA
            // ========================================================
            //
            // Test mora:
            // - pripadati odgovarajućem predmetu
            // - imati odgovarajuću klasu
            // - biti aktivan
            // - imati STATUS = ACTIVE
            // - biti unutar svog perioda dostupnosti
            // ========================================================

            var testIds = await _db.TESTOVI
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
                TempData["ErrorMessage"] =
                    $"Za predmet '{predmetMatrice.Naziv}' " +
                    $"trenutno ne postoji aktivan i validan " +
                    $"test klase {klasaSifra}.";

                return Nazad();
            }

            // ========================================================
            // 10. NASUMIČNI IZBOR TESTA
            // ========================================================

            var testId = testIds[
                Random.Shared.Next(testIds.Count)];

            // ========================================================
            // 11. ODREĐIVANJE ROKA ZA POLAGANJE
            // ========================================================
            //
            // OBNOVA:
            //   Do kraja dana važenja obuke iz V3.
            //
            // STICANJE:
            //   Jedan mjesec od datuma dodjele.
            //
            // Ovo je ručna V3 dodjela, ne opća ručna dodjela.
            // ========================================================

            DateTime? rokZaPolaganje = null;

            if (klasaSifra == "OBNOVA" &&
                predmetMatrice.V3DatumVaziDo.HasValue)
            {
                // Do 23:59:59 na datum isteka obuke
                rokZaPolaganje = predmetMatrice
                    .V3DatumVaziDo.Value.Date
                    .AddDays(1)
                    .AddSeconds(-1);
            }
            else if (klasaSifra == "STICANJE")
            {
                rokZaPolaganje = now.AddMonths(1);
            }

            if (!rokZaPolaganje.HasValue ||
                rokZaPolaganje.Value <= now)
            {
                TempData["ErrorMessage"] =
                    "Nije moguće odrediti validan rok " +
                    "za polaganje ovog testa.";

                return Nazad();
            }

            // ========================================================
            // 12. DEAKTIVACIJA PRETHODNIH ISTEKLIH DODJELA
            // ========================================================
            //
            // Prethodne dodjele ne brišemo.
            // Historija i svi pokušaji ostaju sačuvani.
            //
            // Deaktiviramo samo prethodne aktivne dodjele
            // kojima je rok za polaganje istekao.
            // ========================================================

            var ponovnaDodjela = prethodneDodjele.Any();

            foreach (var staraDodjela in prethodneDodjele
                .Where(x =>
                    x.AKTIVNO == "Y" &&
                    x.ROK_ZA_POLAGANJE.HasValue &&
                    x.ROK_ZA_POLAGANJE.Value < now))
            {
                staraDodjela.AKTIVNO = "N";
                staraDodjela.DATUM_IZMJENE = now;
            }

            // ========================================================
            // 13. KREIRANJE NOVE RUČNE DODJELE
            // ========================================================

            var dodjela = new DodijeljeniTest
            {
                TEST_ID = testId,
                KORISNIK_ID = korisnik.ID,

                DODIJELIO_USER_ID =
                    User.FindFirstValue(ClaimTypes.NameIdentifier),

                DATUM_DODJELE = now,
                ROK_ZA_POLAGANJE = rokZaPolaganje.Value,

                STATUS = "DODIJELJEN",
                AUTO_DODJELA = "N",
                AKTIVNO = "Y",

                TEST_KLASA_ID = klasaId.Value,
                RAZLOG_DODJELE = "RUCNA_DODJELA_V3",

                NAPOMENA = ponovnaDodjela
                    ? $"Ponovna ručna dodjela iz V3 matrice ({klasaSifra})."
                    : $"Ručna dodjela iz V3 matrice ({klasaSifra})."
            };

            _db.DODIJELJENI_TESTOVI.Add(dodjela);

            // ========================================================
            // 14. SNIMANJE I POTVRDA TRANSAKCIJE
            // ========================================================

            await _db.SaveChangesAsync();
            await transakcija.CommitAsync();

            TempData["SuccessMessage"] =
                ponovnaDodjela
                    ? $"Uspješno ponovo dodijeljen test klase {klasaSifra} " +
                      $"za predmet '{predmetMatrice.Naziv}'."
                    : $"Uspješno dodijeljen test klase {klasaSifra} " +
                      $"za predmet '{predmetMatrice.Naziv}'.";

            return Nazad();
        }
    }
}
