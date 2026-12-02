
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Entities;
using SIA.Sapio_LMS.Areas.Admin.Models;
using SIA.Sapio_LMS.Helpers;
using SIA.Sapio_LMS.Services;
using System.Data;

namespace SIA.Sapio_LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class CustomTrainingMatrixController : BaseAdminController
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly UserCustomTrainingMatrixService _customMatrixService;
        private readonly V3MatrixApiService _v3MatrixApiService;

        public CustomTrainingMatrixController(
            ApplicationDbContext dbContext,
            UserCustomTrainingMatrixService customMatrixService,
            V3MatrixApiService v3MatrixApiService)
        {
            _dbContext = dbContext;
            _customMatrixService = customMatrixService;
            _v3MatrixApiService = v3MatrixApiService;
        }


        [HttpGet]
        public async Task<IActionResult> Index(
            int? korisnikId,
            string? search)
        {
            var model = new CustomTrainingMatrixIndexVM
            {
                KorisnikId = korisnikId,
                Search = search
            };

            // Svi aktivni LMS korisnici, bez obzira na tip.
            var korisnici = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(x => x.AKTIVAN == "Y")
                .OrderBy(x => x.PREZIME)
                .ThenBy(x => x.IME)
                .Select(x => new
                {
                    x.ID,
                    x.IME,
                    x.PREZIME
                })
                .ToListAsync();

            ViewBag.Korisnici = korisnici
                .Select(x => new SelectListItem
                {
                    Value = x.ID.ToString(),
                    Text = $"{x.IME} {x.PREZIME}".Trim(),
                    Selected = korisnikId == x.ID
                })
                .ToList();

            // Aktivni predmeti dostupni za dodavanje

            var predmeti = await _dbContext.PREDMETI
                .AsNoTracking()
                .Where(x => x.AKTIVNO == "Y" && x.VRSTA_PROGRAMA_ID == 1)
                .OrderBy(x => x.NAZIV)
                .Select(x => new
                {
                    x.ID,
                    x.NAZIV
                })
                .ToListAsync();


            ViewBag.Predmeti = predmeti
                .Select(x => new SelectListItem
                {
                    Value = x.ID.ToString(),
                    Text = x.NAZIV
                })
                .ToList();

            if (!korisnikId.HasValue)
            {
                return View(model);
            }

            // Provjera odabranog korisnika
            var korisnik = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(x =>
                    x.ID == korisnikId.Value &&
                    x.AKTIVAN == "Y")
                .Select(x => new
                {
                    x.ID,
                    x.IME,
                    x.PREZIME
                })
                .FirstOrDefaultAsync();

            if (korisnik == null)
            {
                TempData["ErrorMessage"] =
                    "Odabrani korisnik nije pronađen ili nije aktivan.";

                return RedirectToAction(nameof(Index));
            }

            model.ImePrezime =
                $"{korisnik.IME} {korisnik.PREZIME}".Trim();

            // Aktivne i deaktivirane veze korisnik-predmet

            model.Predmeti = await _dbContext.KORISNIK_PREDMETI
                .AsNoTracking()
                .Where(x => x.KORISNIK_ID == korisnikId.Value)
                .OrderByDescending(x => x.AKTIVNO)
                .ThenByDescending(x => x.DATUM_DODJELE)
                .Select(x => new CustomTrainingMatrixItemVM
                {
                    ID = x.ID,

                    KorisnikId = x.KORISNIK_ID,
                    PredmetId = x.PREDMET_ID,

                    NazivPredmeta = x.PREDMET != null
                        ? x.PREDMET.NAZIV
                        : "-",

                    DatumDodjele = x.DATUM_DODJELE,

                    DodijelioUserId = x.DODIJELIO_USER_ID,

                    DodijelioImePrezime = _dbContext.Users
                        .Where(u => u.Id == x.DODIJELIO_USER_ID)
                        .Select(u => (u.FirstName + " " + u.LastName).Trim())
                        .FirstOrDefault() ?? "-",

                    DeaktiviraoImePrezime = _dbContext.Users
                        .Where(u => u.Id == x.DEAKTIVIRAO_USER_ID)
                        .Select(u => (u.FirstName + " " + u.LastName).Trim())
                        .FirstOrDefault() ?? "-",

                    Aktivno = x.AKTIVNO == "Y",

                    DatumDeaktivacije = x.DATUM_DEAKTIVACIJE,

                    Napomena = x.NAPOMENA
                })
                .ToListAsync();


            return View(model);
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddSubject(int korisnikId, int predmetId, string? napomena, string? pocetnoStanje, DateTime? pocetniDatumObuke)
        {
            IActionResult Nazad() => RedirectToAction(
                nameof(Index),
                new { korisnikId });

            // ============================================================
            // 1. PROVJERA KORISNIKA
            // ============================================================

            var korisnik = await _dbContext.KORISNICI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.ID == korisnikId &&
                    x.AKTIVAN == "Y");

            if (korisnik == null)
            {
                TempData["ErrorMessage"] =
                    "Korisnik nije pronađen ili nije aktivan.";

                return RedirectToAction(nameof(Index));
            }

            // ============================================================
            // 2. PROVJERA PREDMETA
            // ============================================================

            var predmet = await _dbContext.PREDMETI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.ID == predmetId &&
                    x.AKTIVNO == "Y" &&
                    x.VRSTA_PROGRAMA_ID == 1);

            if (predmet == null)
            {
                TempData["ErrorMessage"] =
                    "Predmet nije pronađen, nije aktivan ili ne pripada dozvoljenoj vrsti programa.";

                return Nazad();
            }

            // ============================================================
            // 3. PROVJERA TRAJANJA OBUKE
            // ============================================================
            // Trajanje mora biti definisano za svaki predmet koji
            // dodajemo u Custom matricu, bez obzira na početno stanje.
            //
            // VRIJEDNOST_MJ = 0 znači neograničeno važenje.
            // ============================================================

            if (!predmet.TRAJANJE_OBUKE_ID.HasValue)
            {
                TempData["ErrorMessage"] =
                    $"Predmet '{predmet.NAZIV}' nema definisano trajanje obuke. " +
                    "Prvo otvorite administraciju predmeta i odaberite trajanje obuke.";

                return Nazad();
            }

            var trajanjeMjeseci = await _dbContext.TRAJANJE_OBUKE
                .AsNoTracking()
                .Where(x => x.ID == predmet.TRAJANJE_OBUKE_ID.Value)
                .Select(x => (int?)x.VRIJEDNOST_MJ)
                .FirstOrDefaultAsync();

            if (!trajanjeMjeseci.HasValue || trajanjeMjeseci.Value < 0)
            {
                TempData["ErrorMessage"] =
                    $"Za predmet '{predmet.NAZIV}' nije pronađeno validno trajanje obuke. " +
                    "Provjerite postavke trajanja u administraciji predmeta.";

                return Nazad();
            }

            // ============================================================
            // 4. PROVJERA POSTOJEĆE VEZE KORISNIK - PREDMET
            // ============================================================

            var postojecaVeza = await _dbContext.KORISNIK_PREDMETI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.KORISNIK_ID == korisnikId &&
                    x.PREDMET_ID == predmetId);

            if (postojecaVeza != null)
            {
                TempData["ErrorMessage"] =
                    postojecaVeza.AKTIVNO == "Y"
                        ? "Ovaj predmet je već aktivan u Custom matrici korisnika."
                        : "Predmet je ranije deaktiviran. Koristite opciju Reaktiviraj.";

                return Nazad();
            }

            // ============================================================
            // 5. PROVJERA POČETNOG STANJA OBUKE
            // ============================================================

            if (pocetnoStanje != "IMA_VAZECU" &&
                pocetnoStanje != "NEMA_VAZECU")
            {
                TempData["ErrorMessage"] =
                    "Morate odabrati početno stanje obuke: " +
                    "'Ima važeću obuku' ili 'Nema važeću obuku'.";

                return Nazad();
            }

            DateTime? datumZaSnimanje = null;

            // ============================================================
            // 6. KORISNIK IMA VAŽEĆU OBUKU
            // ============================================================

            if (pocetnoStanje == "IMA_VAZECU")
            {
                // Datum posljednje obuke je obavezan.

                if (!pocetniDatumObuke.HasValue)
                {
                    TempData["ErrorMessage"] =
                        "Odabrali ste da korisnik ima važeću obuku. " +
                        "Morate unijeti datum posljednje završene obuke.";

                    return Nazad();
                }

                datumZaSnimanje = pocetniDatumObuke.Value.Date;

                // Datum ne može biti u budućnosti.

                if (datumZaSnimanje.Value > DateTime.Today)
                {
                    TempData["ErrorMessage"] =
                        "Datum posljednje obuke ne može biti u budućnosti.";

                    return Nazad();
                }

                // Ako je trajanje neograničeno (0 mjeseci),
                // obuka nema datum isteka.

                if (trajanjeMjeseci.Value > 0)
                {
                    DateTime vaziDo;

                    try
                    {
                        vaziDo = datumZaSnimanje.Value
                            .AddMonths(trajanjeMjeseci.Value);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        TempData["ErrorMessage"] =
                            "Nije moguće izračunati datum važenja obuke. " +
                            "Provjerite datum i trajanje obuke.";

                        return Nazad();
                    }

                    // Provjera je li obuka već istekla.

                    if (vaziDo.Date < DateTime.Today)
                    {
                        TempData["ErrorMessage"] =
                            $"Obuka za predmet '{predmet.NAZIV}' " +
                            $"istekla je {vaziDo:dd.MM.yyyy.}, " +
                            $"prema definisanom trajanju od {trajanjeMjeseci.Value} mjeseci. " +
                            "Odaberite 'Nema važeću obuku' ili provjerite uneseni datum.";

                        return Nazad();
                    }
                }
            }

            // ============================================================
            // 7. KORISNIK NEMA VAŽEĆU OBUKU
            // ============================================================
            // U ovom slučaju ne koristimo eventualno poslani datum.
            // Početni datum uvijek mora biti NULL.
            // ============================================================

            if (pocetnoStanje == "NEMA_VAZECU")
            {
                datumZaSnimanje = null;
            }

            // ============================================================
            // 8. KREIRANJE VEZE KORISNIK - PREDMET
            // ============================================================

            var novaVeza = new KorisnikPredmet
            {
                KORISNIK_ID = korisnikId,
                PREDMET_ID = predmetId,

                DATUM_DODJELE = DateTime.Now,
                DODIJELIO_USER_ID = CurrentUserId,

                AKTIVNO = "Y",

                POCETNO_STANJE = pocetnoStanje,
                POCETNI_DATUM_OBUKE = datumZaSnimanje,

                NAPOMENA = string.IsNullOrWhiteSpace(napomena)
                    ? null
                    : napomena.Trim()
            };

            // ============================================================
            // 9. SNIMANJE U BAZU
            // ============================================================

            _dbContext.KORISNIK_PREDMETI.Add(novaVeza);

            await _dbContext.SaveChangesAsync();

            // ============================================================
            // 10. PORUKA O USPJEŠNOJ DODJELI
            // ============================================================

            TempData["ImportMessage"] =
                pocetnoStanje == "IMA_VAZECU"
                    ? $"Predmet '{predmet.NAZIV}' uspješno je dodan u Custom matricu. " +
                      $"Početni datum obuke: {datumZaSnimanje:dd.MM.yyyy.}"
                    : $"Predmet '{predmet.NAZIV}' uspješno je dodan u Custom matricu. " +
                      "Korisnik nema evidentiranu važeću obuku.";

            return Nazad();
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id, int korisnikId)
        {
            var veza = await _dbContext.KORISNIK_PREDMETI
                .FirstOrDefaultAsync(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnikId);

            if (veza == null)
            {
                TempData["ErrorMessage"] =
                    "Veza korisnika i predmeta nije pronađena.";

                return RedirectToAction(
                    nameof(Index),
                    new { korisnikId });
            }

            if (veza.AKTIVNO != "Y")
            {
                TempData["ErrorMessage"] =
                    "Ovaj predmet je već deaktiviran.";

                return RedirectToAction(
                    nameof(Index),
                    new { korisnikId });
            }

            var now = DateTime.Now;

            // Deaktiviramo obavezu bez brisanja zapisa
            veza.AKTIVNO = "N";
            veza.DATUM_DEAKTIVACIJE = now;
            veza.DEAKTIVIRAO_USER_ID = CurrentUserId;

            // ------------------------------------------------------------
            // Deaktivacija aktivnih dodjela testova za ovaj predmet
            // ------------------------------------------------------------
            //
            // Korisnik više nema obavezu za ovaj predmet, pa nema
            // potrebe da polaže test. Izuzetak je kada predmet i dalje
            // pripada njegovoj V3 matrici ili aktivnoj Ostaloj matrici:
            // tada obaveza postoji, pa dodjele ne diramo.
            //
            // Isto pravilo kao kod uklanjanja iz Ostale matrice:
            // - dodjela bez pokušaja  -> STATUS = PONISTENO
            // - dodjela s pokušajima  -> samo AKTIVNO = N
            // ------------------------------------------------------------

            var (obavezaPostoji, napomena) =
                await PredmetOstajeObavezaAsync(korisnikId, veza.PREDMET_ID);

            int brojPonistenih = 0;
            int brojDeaktiviranih = 0;

            if (!obavezaPostoji)
            {
                var aktivneDodjele = await _dbContext.DODIJELJENI_TESTOVI
                    .Where(x =>
                        x.KORISNIK_ID == korisnikId &&
                        x.AKTIVNO == "Y" &&
                        x.TEST.PREDMET_ID == veza.PREDMET_ID)
                    .ToListAsync();

                var dodjelaIds = aktivneDodjele.Select(x => x.ID).ToList();

                var dodjeleSaPokusajima = await _dbContext.POLAGANJE_TESTA
                    .AsNoTracking()
                    .Where(x =>
                        x.DODIJELJENI_TEST_ID.HasValue &&
                        dodjelaIds.Contains(x.DODIJELJENI_TEST_ID.Value) &&
                        x.STATUS != "CANCELLED")
                    .Select(x => x.DODIJELJENI_TEST_ID!.Value)
                    .Distinct()
                    .ToListAsync();

                foreach (var dodjela in aktivneDodjele)
                {
                    dodjela.AKTIVNO = "N";
                    dodjela.DATUM_IZMJENE = now;

                    if (!dodjeleSaPokusajima.Contains(dodjela.ID))
                    {
                        dodjela.STATUS = "PONISTENO";
                        brojPonistenih++;
                    }
                    else
                    {
                        brojDeaktiviranih++;
                    }
                }
            }

            await _dbContext.SaveChangesAsync();

            var poruka =
                "Predmet je uspješno deaktiviran u Custom matrici korisnika.";

            if (brojPonistenih + brojDeaktiviranih > 0)
            {
                poruka +=
                    $" Deaktivirano dodjela testa: {brojPonistenih + brojDeaktiviranih}.";
            }

            if (!string.IsNullOrWhiteSpace(napomena))
            {
                poruka += " " + napomena;
            }

            TempData["ImportMessage"] = poruka;

            return RedirectToAction(
                nameof(Index),
                new { korisnikId });
        }



        // Provjerava da li predmet i nakon uklanjanja iz Custom
        // matrice ostaje obaveza korisnika (V3 ili Ostala matrica).
        // Ako V3 provjera ne uspije, iz opreza vraćamo "obaveza
        // postoji" da ne bismo pogrešno ugasili dodjelu.
        private async Task<(bool obavezaPostoji, string? napomena)>
            PredmetOstajeObavezaAsync(int korisnikId, int predmetId)
        {
            var uOstaloj = await _dbContext.OSTALE_OBUKE_MATRICA
                .AsNoTracking()
                .AnyAsync(x =>
                    x.KORISNIK_ID == korisnikId &&
                    x.PREDMET_ID == predmetId &&
                    x.AKTIVNO == "Y");

            if (uOstaloj)
            {
                return (true,
                    "Dodjele testa nisu deaktivirane jer predmet " +
                    "pripada Ostaloj matrici korisnika.");
            }

            var podaci = await (
                from k in _dbContext.KORISNICI
                from p in _dbContext.PREDMETI
                where k.ID == korisnikId && p.ID == predmetId
                select new
                {
                    k.TIP_KORISNIKA_ID,
                    k.ACCESS_KEY,
                    p.V3_ID_OBUKE
                })
                .AsNoTracking()
                .FirstOrDefaultAsync();

            if (podaci == null ||
                podaci.TIP_KORISNIKA_ID != 1 ||
                !podaci.V3_ID_OBUKE.HasValue)
            {
                return (false, null);
            }

            if (!podaci.ACCESS_KEY.HasValue || podaci.ACCESS_KEY.Value <= 0)
            {
                return (true,
                    "Dodjele testa nisu deaktivirane jer nije moguće " +
                    "provjeriti V3 matricu korisnika (nedostaje ACCESS_KEY).");
            }

            try
            {
                var v3Matrix = await _v3MatrixApiService
                    .GetMatrixByRadnikAsync(podaci.ACCESS_KEY.Value);

                if (v3Matrix?.ProgramIds == null)
                {
                    return (true,
                        "Dodjele testa nisu deaktivirane jer V3 matrica " +
                        "nije dostupna. Provjerite ručno.");
                }

                if (v3Matrix.ProgramIds.Contains(podaci.V3_ID_OBUKE.Value))
                {
                    return (true,
                        "Dodjele testa nisu deaktivirane jer predmet " +
                        "pripada V3 matrici korisnika.");
                }

                return (false, null);
            }
            catch
            {
                return (true,
                    "Dodjele testa nisu deaktivirane jer V3 matrica " +
                    "nije dostupna. Provjerite ručno.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reactivate(int id, int korisnikId)
        {
            var veza = await _dbContext.KORISNIK_PREDMETI
                .FirstOrDefaultAsync(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnikId);

            if (veza == null)
            {
                TempData["ErrorMessage"] =
                    "Veza korisnika i predmeta nije pronađena.";

                return RedirectToAction(
                    nameof(Index),
                    new { korisnikId });
            }

            if (veza.AKTIVNO == "Y")
            {
                TempData["ErrorMessage"] =
                    "Ovaj predmet je već aktivan u Custom matrici.";

                return RedirectToAction(
                    nameof(Index),
                    new { korisnikId });
            }

            // Provjera da predmet i dalje postoji i da je aktivan
            var predmetAktivan = await _dbContext.PREDMETI
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ID == veza.PREDMET_ID &&
                    x.AKTIVNO == "Y" &&
                    x.VRSTA_PROGRAMA_ID == 1);

            if (!predmetAktivan)
            {
                TempData["ErrorMessage"] =
                    "Predmet više nije aktivan ili ne pripada dozvoljenoj vrsti programa.";

                return RedirectToAction(
                    nameof(Index),
                    new { korisnikId });
            }

            // Ponovo aktiviramo postojeću vezu
            veza.AKTIVNO = "Y";
            veza.DATUM_DODJELE = DateTime.Now;
            veza.DODIJELIO_USER_ID = CurrentUserId;

            veza.DATUM_DEAKTIVACIJE = null;
            veza.DEAKTIVIRAO_USER_ID = null;

            await _dbContext.SaveChangesAsync();

            TempData["ImportMessage"] =
                "Predmet je uspješno reaktiviran u Custom matrici korisnika.";

            return RedirectToAction(
                nameof(Index),
                new { korisnikId });
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignFromCustom(string userId, int predmetId)
        {
            IActionResult Nazad() => RedirectToAction(
                "Details",
                "InternalUsersManagement",
                new { area = "Admin", userId });

            // ============================================================
            // 1. PROVJERA PARAMETARA I KORISNIKA
            // ============================================================

            if (string.IsNullOrWhiteSpace(userId) || predmetId <= 0)
                return BadRequest("Neispravni podaci za dodjelu testa.");

            var korisnik = await _dbContext.KORISNICI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.USER_ID == userId &&
                    x.AKTIVAN == "Y");

            if (korisnik == null)
            {
                TempData["CustomMatrixErrorMessage"] =
                    "Aktivni LMS korisnik nije pronađen.";

                return Nazad();
            }

            // ============================================================
            // 2. PROVJERA CUSTOM MATRICE I VAŽENJA OBUKE
            // ============================================================
            // Custom matrica koristi:
            // - inicijalnu evidenciju
            // - posljednje uspješno LMS polaganje
            // - trajanje obuke definisano na predmetu
            //
            // Ne koristimo V3 API za računanje važenja.
            // ============================================================

            var matrica = await _customMatrixService
                .GetForKorisnikAsync(korisnik.ID, null);

            var predmetMatrice = matrica.Predmeti
                .FirstOrDefault(x => x.PredmetId == predmetId);

            if (predmetMatrice == null)
            {
                TempData["CustomMatrixErrorMessage"] =
                    "Predmet nije pronađen u aktivnoj Custom matrici korisnika.";

                return Nazad();
            }

            if (!predmetMatrice.PrikaziDugmeDodjele ||
                string.IsNullOrWhiteSpace(predmetMatrice.PreporucenaKlasaTesta))
            {
                TempData["CustomMatrixErrorMessage"] =
                    predmetMatrice.RazlogNemoguceDodjele
                    ?? "Prema trenutnom stanju obuke nova dodjela nije dozvoljena.";

                return Nazad();
            }

            var klasaSifra = predmetMatrice.PreporucenaKlasaTesta;

            var now = DateTime.Now;

            // ============================================================
            // 3. TRANSAKCIJA
            // ============================================================

            await using var transakcija = await _dbContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable);

            // ============================================================
            // 4. PONOVNA PROVJERA VEZE KORISNIK - PREDMET
            // ============================================================

            var vezaAktivna = await _dbContext.KORISNIK_PREDMETI
                .AsNoTracking()
                .AnyAsync(x =>
                    x.KORISNIK_ID == korisnik.ID &&
                    x.PREDMET_ID == predmetId &&
                    x.AKTIVNO == "Y");

            if (!vezaAktivna)
            {
                TempData["CustomMatrixErrorMessage"] =
                    "Predmet više nije aktivan u Custom matrici korisnika.";

                return Nazad();
            }

            // ============================================================
            // 5. PROVJERA PREDMETA I TRAJANJA OBUKE
            // ============================================================

            var predmet = await _dbContext.PREDMETI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.ID == predmetId &&
                    x.AKTIVNO == "Y" &&
                    x.VRSTA_PROGRAMA_ID == 1);

            if (predmet == null)
            {
                TempData["CustomMatrixErrorMessage"] =
                    "Predmet nije aktivan ili nije dostupan za dodjelu.";

                return Nazad();
            }

            var trajanjeMjeseci = await _dbContext.TRAJANJE_OBUKE
                .AsNoTracking()
                .Where(x => x.ID == predmet.TRAJANJE_OBUKE_ID)
                .Select(x => (int?)x.VRIJEDNOST_MJ)
                .FirstOrDefaultAsync();

            if (!trajanjeMjeseci.HasValue || trajanjeMjeseci.Value < 0)
            {
                TempData["CustomMatrixErrorMessage"] =
                    $"Za predmet '{predmet.NAZIV}' nije definisano validno trajanje obuke.";

                return Nazad();
            }

            // ============================================================
            // 6. PRETHODNE DODJELE TESTOVA
            // ============================================================
            // Gledamo sve testove istog predmeta.
            // Prethodna istekla dodjela ne blokira novu ručnu dodjelu.
            // ============================================================

            var prethodneDodjele = await _dbContext.DODIJELJENI_TESTOVI
                .Where(x =>
                    x.KORISNIK_ID == korisnik.ID &&
                    x.TEST.PREDMET_ID == predmetId)
                .OrderByDescending(x => x.DATUM_DODJELE)
                .ThenByDescending(x => x.ID)
                .ToListAsync();

            var postojiVazecaDodjela = prethodneDodjele.Any(x =>
                x.AKTIVNO == "Y" &&
                (
                    !x.ROK_ZA_POLAGANJE.HasValue ||
                    x.ROK_ZA_POLAGANJE.Value >= now
                ));

            if (postojiVazecaDodjela)
            {
                TempData["CustomMatrixErrorMessage"] =
                    "Korisnik već ima aktivnu dodjelu testa za ovaj predmet " +
                    "i rok za polaganje još traje.";

                return Nazad();
            }

            // ============================================================
            // 7. PROVJERA NERIJEŠENIH POLAGANJA
            // ============================================================

            var nerijesenoPolaganje = await _dbContext.POLAGANJE_TESTA
                .AsNoTracking()
                .AnyAsync(x =>
                    x.KORISNIK_ID == korisnik.ID &&
                    x.Test.PREDMET_ID == predmetId &&
                    (
                        (x.STATUS == "IN_PROGRESS" &&
                         x.VRIJEME_ISTEKA >= now) ||
                        x.STATUS == "PENDING_REVIEW"
                    ));

            if (nerijesenoPolaganje)
            {
                TempData["CustomMatrixErrorMessage"] =
                    "Postoji polaganje u toku ili pokušaj koji čeka ocjenjivanje. " +
                    "Nova dodjela trenutno nije dozvoljena.";

                return Nazad();
            }

            // ============================================================
            // 8. PRONALAZAK KLASE TESTA
            // ============================================================
            // STICANJE - nema važeću obuku ili je obuka istekla
            // OBNOVA   - obuka ističe unutar 60 dana
            // ============================================================

            var klasaId = await _dbContext.TEST_KLASE
                .AsNoTracking()
                .Where(x =>
                    x.SIFRA == klasaSifra &&
                    x.AKTIVNO == "Y")
                .Select(x => (int?)x.ID)
                .FirstOrDefaultAsync();

            if (!klasaId.HasValue)
            {
                TempData["CustomMatrixErrorMessage"] =
                    $"Klasa testa {klasaSifra} nije pronađena ili nije aktivna.";

                return Nazad();
            }

            // ============================================================
            // 9. VALIDNI TESTOVI ODGOVARAJUĆE KLASE
            // ============================================================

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
                TempData["CustomMatrixErrorMessage"] =
                    $"Za predmet '{predmet.NAZIV}' trenutno ne postoji " +
                    $"aktivan i validan test klase {klasaSifra}.";

                return Nazad();
            }

            // ============================================================
            // 10. NASUMIČNI IZBOR TESTA
            // ============================================================

            var testId = testIds[Random.Shared.Next(testIds.Count)];

            // ============================================================
            // 11. ROK ZA POLAGANJE
            // ============================================================
            // STICANJE - 1 mjesec od dodjele
            // OBNOVA   - 2 mjeseca od dodjele
            // (RokPolaganjaHelper)
            // ============================================================

            DateTime? rokZaPolaganje =
                RokPolaganjaHelper.IzracunajRok(klasaSifra, now);

            // ============================================================
            // 12. DEAKTIVACIJA PRETHODNIH ISTEKLIH DODJELA
            // ============================================================
            // Čuvamo sve prethodne zapise i historiju polaganja.
            // Deaktiviramo samo stare dodjele kojima je rok istekao.
            // ============================================================

            var ponovnaDodjela = prethodneDodjele.Any();

            foreach (var staraDodjela in prethodneDodjele.Where(x =>
                x.AKTIVNO == "Y" &&
                x.ROK_ZA_POLAGANJE.HasValue &&
                x.ROK_ZA_POLAGANJE.Value < now))
            {
                staraDodjela.AKTIVNO = "N";
            }

            // ============================================================
            // 13. KREIRANJE NOVE DODJELE
            // ============================================================

            var novaDodjela = new DodijeljeniTest
            {
                TEST_ID = testId,
                KORISNIK_ID = korisnik.ID,
                DODIJELIO_USER_ID = CurrentUserId,

                DATUM_DODJELE = now,
                ROK_ZA_POLAGANJE = rokZaPolaganje.Value,

                STATUS = "DODIJELJEN",
                AUTO_DODJELA = "N",
                AKTIVNO = "Y",

                TEST_KLASA_ID = klasaId.Value,
                RAZLOG_DODJELE = "RUCNA_DODJELA_CUSTOM",

                NAPOMENA = ponovnaDodjela
                    ? $"Ponovna ručna dodjela iz Custom matrice ({klasaSifra})."
                    : $"Ručna dodjela iz Custom matrice ({klasaSifra})."
            };

            _dbContext.DODIJELJENI_TESTOVI.Add(novaDodjela);

            // ============================================================
            // 14. SNIMANJE
            // ============================================================

            await _dbContext.SaveChangesAsync();
            await transakcija.CommitAsync();

            TempData["CustomMatrixSuccessMessage"] =
                ponovnaDodjela
                    ? $"Uspješno ponovo dodijeljen test klase {klasaSifra} " +
                      $"za predmet '{predmet.NAZIV}'."
                    : $"Uspješno dodijeljen test klase {klasaSifra} " +
                      $"za predmet '{predmet.NAZIV}'.";

            return Nazad();
        }


    }
}
