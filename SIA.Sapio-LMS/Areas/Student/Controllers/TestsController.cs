using Microsoft.AspNetCore.Mvc;
using SIA.Sapio_LMS.Services;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Entities;
using SIA.Sapio_LMS.Areas.Student.Models;

namespace SIA.Sapio_LMS.Areas.Student.Controllers
{
    [Area("Student")]
    public class TestsController : BaseStudentController
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly AssignmentStatusService _assignmentStatusService;

        public TestsController(
            ApplicationDbContext dbContext,
            AssignmentStatusService assignmentStatusService)
        {
            _dbContext = dbContext;
            _assignmentStatusService = assignmentStatusService;
        }




        public async Task<IActionResult> Index()
        {
            var now = DateTime.Now;

            var korisnik = await _dbContext.KORISNICI
                .FirstOrDefaultAsync(x => x.USER_ID == CurrentUserId);

            if (korisnik == null)
            {
                return View(new List<StudentAssignedTestVM>());
            }

            // Dohvat svih aktivnih dodjela korisnika.
            // Ne filtriramo istekle rokove jer ih želimo prikazati studentu.
            var dodijeljeniTestovi = await _dbContext.DODIJELJENI_TESTOVI
                .AsNoTracking()
                .Where(x =>
                    x.KORISNIK_ID == korisnik.ID &&
                    x.AKTIVNO == "Y")
                .Select(x => new StudentAssignedTestVM
                {
                    // ID konkretne dodjele
                    DodjelaId = x.ID,

                    TestId = x.TEST_ID,
                    NazivTesta = x.TEST.NAZIV,
                    Opis = x.TEST.OPIS,

                    Predmet = x.TEST.Predmet != null
                        ? x.TEST.Predmet.NAZIV
                        : null,

                    DatumOd = x.TEST.DATUM_OD,
                    DatumDo = x.TEST.DATUM_DO,

                    RokZaPolaganje = x.ROK_ZA_POLAGANJE,

                    VrijemeTrajanjaMin = x.TEST.VRIJEME_TRAJANJA_MIN,
                    BrojPokusajaDozvoljeno = x.TEST.BROJ_POKUSAJA,

                    // Brojimo pokušaje samo ove dodjele
                    BrojPokusajaIskoristeno = _dbContext.POLAGANJE_TESTA
                        .Count(p =>
                            p.DODIJELJENI_TEST_ID == x.ID &&
                            p.KORISNIK_ID == korisnik.ID &&
                            p.STATUS != "CANCELLED"),

                    MozePolagati = false
                })
                .ToListAsync();

            // Dohvat svih polaganja za ovog korisnika.
            var polaganja = await _dbContext.POLAGANJE_TESTA
                .AsNoTracking()
                .Where(x =>
                    x.KORISNIK_ID == korisnik.ID)
                .Select(x => new
                {
                    x.DODIJELJENI_TEST_ID,
                    x.TEST_ID,
                    x.STATUS,
                    x.IS_PASSED,
                    x.VRIJEME_ISTEKA
                })
                .ToListAsync();

            foreach (var test in dodijeljeniTestovi)
            {
                // Pokušaji koji pripadaju konkretnoj dodjeli
                var polaganjaDodjele = polaganja
                    .Where(x => x.DODIJELJENI_TEST_ID == test.DodjelaId)
                    .ToList();

                var imaAktivnoPolaganje = polaganjaDodjele.Any(x =>
                    x.STATUS == "IN_PROGRESS" &&
                    x.VRIJEME_ISTEKA >= now);

                var vecPolozio = polaganjaDodjele.Any(x =>
                    x.IS_PASSED == "Y");

                var naOcjenjivanju = polaganjaDodjele.Any(x =>
                    x.STATUS == "PENDING_REVIEW");

                var individualniRokIstekao =
                    test.RokZaPolaganje.HasValue &&
                    test.RokZaPolaganje.Value < now;

                var testJosNijeDostupan =
                    test.DatumOd.HasValue &&
                    test.DatumOd.Value > now;

                var nemaPokusaja =
                    test.BrojPokusajaPreostalo <= 0;

                // Uspješno završena dodjela
                if (vecPolozio)
                {
                    test.MozePolagati = false;
                    test.StatusDostupnosti = "Položen";
                    test.RazlogNedostupnosti =
                        "Test je već uspješno položen.";
                }
                // Polaganje koje je već započeto
                else if (imaAktivnoPolaganje)
                {
                    test.MozePolagati = true;
                    test.StatusDostupnosti = "U toku";
                    test.RazlogNedostupnosti = null;
                }
                // Čekanje ocjenjivanja eseja
                else if (naOcjenjivanju)
                {
                    test.MozePolagati = false;
                    test.StatusDostupnosti = "Na ocjenjivanju";
                    test.RazlogNedostupnosti =
                        "Rezultat testa još nije konačan.";
                }
                else if (individualniRokIstekao)
                {
                    test.MozePolagati = false;
                    test.StatusDostupnosti = "Rok istekao";
                    test.RazlogNedostupnosti =
                        "Istekao je individualni rok za polaganje testa.";
                }
                // Istek perioda testa (DATUM_DO) namjerno ne
                // blokira polaganje: dodijeljeni test važi do
                // individualnog roka dodjele.
                else if (testJosNijeDostupan)
                {
                    test.MozePolagati = false;
                    test.StatusDostupnosti = "Test nije dostupan";
                    test.RazlogNedostupnosti =
                        "Test trenutno nije dostupan za polaganje.";
                }
                else if (nemaPokusaja)
                {
                    test.MozePolagati = false;
                    test.StatusDostupnosti = "Nema pokušaja";
                    test.RazlogNedostupnosti =
                        "Iskorišteni su svi dozvoljeni pokušaji.";
                }
                else
                {
                    test.MozePolagati = true;
                    test.StatusDostupnosti = "Dostupno";
                    test.RazlogNedostupnosti = null;
                }
            }

            return View(dodijeljeniTestovi
                .OrderBy(x => x.RokZaPolaganje ?? DateTime.MaxValue)
                .ThenBy(x => x.NazivTesta)
                .ToList());
        }






        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(int id)
        {
            var now = DateTime.Now;

            var korisnik = await _dbContext.KORISNICI
                .FirstOrDefaultAsync(x => x.USER_ID == CurrentUserId);

            if (korisnik == null)
            {
                TempData["ErrorMessage"] =
                    "Nije pronađen LMS korisnik za trenutno prijavljenog studenta.";

                return RedirectToAction(nameof(Index));
            }

            // ------------------------------------------------------------
            // ZAŠTITA OD DVOSTRUKOG POKRETANJA
            // ------------------------------------------------------------
            //
            // Dvostruki klik ili dva taba ne smiju napraviti dva
            // pokušaja. Zaključavamo red dodjele (uslovni UPDATE)
            // do kraja transakcije. Drugi zahtjev čeka, a zatim
            // vidi već kreiran pokušaj i samo ga nastavlja.
            //
            // Ako ne dođemo do CommitAsync, transakcija se
            // poništava i ništa nije promijenjeno.
            // ------------------------------------------------------------

            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            var zakljucano = await _dbContext.DODIJELJENI_TESTOVI
                .Where(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnik.ID &&
                    x.AKTIVNO == "Y")
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.DATUM_IZMJENE, now));

            if (zakljucano != 1)
            {
                TempData["ErrorMessage"] =
                    "Dodjela testa nije pronađena ili više nije aktivna.";

                return RedirectToAction(nameof(Index));
            }

            // Parametar id predstavlja DODIJELJENI_TESTOVI.ID.
            // Pronalazimo samo aktivnu dodjelu trenutnog korisnika.
            var dodjela = await _dbContext.DODIJELJENI_TESTOVI
                .Include(x => x.TEST)
                .FirstOrDefaultAsync(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnik.ID &&
                    x.AKTIVNO == "Y");

            if (dodjela == null || dodjela.TEST == null)
            {
                TempData["ErrorMessage"] =
                    "Dodjela testa nije pronađena ili više nije aktivna.";

                return RedirectToAction(nameof(Index));
            }

            var test = dodjela.TEST;

            // Provjera da li test postoji i nije draft.
            //
            // Dodijeljeni test se polaže do individualnog roka
            // dodjele (ROK_ZA_POLAGANJE), čak i ako je test u
            // međuvremenu istekao ili arhiviran. Period važenja
            // testa (DATUM_OD / DATUM_DO) i STATUS = ACTIVE
            // ograničavaju samo NOVE dodjele.
            if (test.AKTIVNO != "Y" || test.STATUS == "DRAFT")
            {
                TempData["ErrorMessage"] =
                    "Test trenutno nije aktivan.";

                return RedirectToAction(nameof(Index));
            }

            // Sva polaganja koja pripadaju ovoj konkretnoj dodjeli.
            var polaganjaDodjele = await _dbContext.POLAGANJE_TESTA
                .Where(x =>
                    x.DODIJELJENI_TEST_ID == dodjela.ID &&
                    x.KORISNIK_ID == korisnik.ID)
                .OrderByDescending(x => x.DATUM_POCETKA)
                .ToListAsync();

            // Ako je test položen, ne dozvoljavamo novo polaganje
            // u okviru iste dodjele.
            if (polaganjaDodjele.Any(x => x.IS_PASSED == "Y"))
            {
                TempData["ErrorMessage"] =
                    "Ovaj test ste već uspješno položili.";

                return RedirectToAction(nameof(Index));
            }

            // Ako se čeka ocjenjivanje eseja, novi pokušaj nije dozvoljen.
            if (polaganjaDodjele.Any(x => x.STATUS == "PENDING_REVIEW"))
            {
                TempData["ErrorMessage"] =
                    "Vaš prethodni pokušaj još čeka ocjenjivanje.";

                return RedirectToAction(nameof(Index));
            }

            // Provjera postojećeg započetog polaganja ove dodjele.
            var aktivnoPolaganje = polaganjaDodjele
                .FirstOrDefault(x => x.STATUS == "IN_PROGRESS");

            if (aktivnoPolaganje != null)
            {
                // Ako je vrijeme pokušaja isteklo, završavamo ga.

                if (now >= aktivnoPolaganje.VRIJEME_ISTEKA)
                {
                    // Vrijeme je isteklo, ali ovdje NE mijenjamo
                    // status polaganja niti brišemo odgovore.
                    //
                    // Hangfire ExpiredTestAttemptsJob će:
                    // 1. Preuzeti sačuvane odgovore.
                    // 2. Izvršiti bodovanje.
                    // 3. Završiti polaganje.
                    // 4. Postaviti TIME_EXPIRED ili PENDING_REVIEW.

                    TempData["ErrorMessage"] =
                        "Vrijeme za prethodno započeto polaganje je isteklo. " +
                        "Rezultat će biti dostupan nakon automatske obrade.";

                    return RedirectToAction(nameof(Index));
                }


                // Nastavak prethodno započetog pokušaja.
                // Individualni rok dodjele ne prekida pokušaj
                // koji je započet prije isteka tog roka.
                var imaPitanja = await _dbContext.POLAGANJE_PITANJA
                    .AnyAsync(x =>
                        x.POLAGANJE_TESTA_ID == aktivnoPolaganje.ID);

                if (!imaPitanja)
                {
                    await GeneratePolaganjeQuestionsAsync(
                        aktivnoPolaganje.ID,
                        test.ID,
                        test.RANDOM_PITANJA,
                        test.RANDOM_ODGOVORI
                    );
                }

                await transaction.CommitAsync();

                return RedirectToAction(
                    nameof(Take),
                    new { id = aktivnoPolaganje.ID });
            }

            // Provjera individualnog roka dodjele.
            if (dodjela.ROK_ZA_POLAGANJE.HasValue &&
                now > dodjela.ROK_ZA_POLAGANJE.Value)
            {
                TempData["ErrorMessage"] =
                    "Rok za polaganje ovog testa istekao je " +
                    dodjela.ROK_ZA_POLAGANJE.Value.ToString("dd.MM.yyyy HH:mm") +
                    ".";

                return RedirectToAction(nameof(Index));
            }

            // Test još nije počeo važiti (zakazan).
            // Istek perioda testa (DATUM_DO) ovdje namjerno
            // ne provjeravamo - važi individualni rok dodjele.
            if (test.DATUM_OD > now)
            {
                TempData["ErrorMessage"] =
                    "Test još nije dostupan za polaganje.";

                return RedirectToAction(nameof(Index));
            }

            // Broj pokušaja računamo isključivo za ovu dodjelu.
            var brojPokusaja = polaganjaDodjele
                .Count(x => x.STATUS != "CANCELLED");

            if (brojPokusaja >= test.BROJ_POKUSAJA)
            {
                TempData["ErrorMessage"] =
                    "Iskoristili ste maksimalan broj pokušaja za ovu dodjelu testa.";

                return RedirectToAction(nameof(Index));
            }

            // Kreiranje novog pokušaja povezanog s dodjelom.
            var polaganje = new PolaganjeTesta
            {
                DODIJELJENI_TEST_ID = dodjela.ID,
                TEST_ID = test.ID,
                KORISNIK_ID = korisnik.ID,

                DATUM_POCETKA = now,
                VRIJEME_ISTEKA = now.AddMinutes(test.VRIJEME_TRAJANJA_MIN),

                STATUS = "IN_PROGRESS",
                REDNI_BROJ_POKUSAJA = brojPokusaja + 1,

                DATUM_KREIRANJA = now
            };

            _dbContext.POLAGANJE_TESTA.Add(polaganje);

            await _dbContext.SaveChangesAsync();

            // Generisanje pitanja za novi pokušaj.
            await GeneratePolaganjeQuestionsAsync(
                polaganje.ID,
                test.ID,
                test.RANDOM_PITANJA,
                test.RANDOM_ODGOVORI
            );

            await transaction.CommitAsync();

            return RedirectToAction(
                nameof(Take),
                new { id = polaganje.ID });
        }




        public async Task<IActionResult> Take(int id)
        {
            var now = DateTime.Now;

            // =====================================================
            // 1. PROVJERA STUDENTA
            // =====================================================

            var korisnik = await _dbContext.KORISNICI
                .FirstOrDefaultAsync(x => x.USER_ID == CurrentUserId);

            if (korisnik == null)
                return RedirectToAction(nameof(Index));

            // =====================================================
            // 2. DOHVAT POLAGANJA
            // =====================================================

            var polaganje = await _dbContext.POLAGANJE_TESTA
                .Include(x => x.Test)
                    .ThenInclude(x => x.Predmet)
                .FirstOrDefaultAsync(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnik.ID);

            if (polaganje == null)
                return NotFound();

            // =====================================================
            // 3. PROVJERA AKTIVNOSTI DODJELE
            // =====================================================

            var dodjelaAktivna = await _dbContext.DODIJELJENI_TESTOVI
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ID == polaganje.DODIJELJENI_TEST_ID &&
                    x.KORISNIK_ID == korisnik.ID &&
                    x.AKTIVNO == "Y" &&
                    x.STATUS != "PONISTENO");

            if (!dodjelaAktivna)
            {
                TempData["ErrorMessage"] =
                    "Dodjela ovog testa više nije aktivna ili je poništena.";

                return RedirectToAction(nameof(Index));
            }

            // =====================================================
            // 4. PROVJERA STATUSA POLAGANJA
            // =====================================================

            if (polaganje.STATUS != "IN_PROGRESS")
            {
                return RedirectToAction(nameof(Index));
            }

            // =====================================================
            // 5. PROVJERA ISTEKA VREMENA
            // =====================================================


            if (now >= polaganje.VRIJEME_ISTEKA)
            {
                // Ne završavamo polaganje ovdje.
                // Hangfire će obraditi prethodno sačuvane
                // odgovore i zaključiti test.

                TempData["ErrorMessage"] =
                    "Vrijeme za polaganje je isteklo. " +
                    "Rezultat će biti dostupan nakon automatske obrade.";

                return RedirectToAction(nameof(Index));
            }


            // =====================================================
            // 6. PITANJA KONKRETNOG POLAGANJA
            // =====================================================

            var polaganjePitanja = await _dbContext.POLAGANJE_PITANJA
                .AsNoTracking()
                .Where(x => x.POLAGANJE_TESTA_ID == polaganje.ID)
                .OrderBy(x => x.REDOSLIJED)
                .ToListAsync();

            var testPitanja = await _dbContext.TEST_PITANJA
                .AsNoTracking()
                .Include(x => x.TipPitanja)
                .Where(x => x.TEST_ID == polaganje.TEST_ID)
                .ToListAsync();

            // =====================================================
            // 7. PONUĐENI ODGOVORI KONKRETNOG POLAGANJA
            // =====================================================

            var polaganjeOdgovori = await (
                from pp in _dbContext.POLAGANJE_PITANJA
                join po in _dbContext.POLAGANJE_ODGOVORI
                    on pp.ID equals po.POLAGANJE_PITANJE_ID
                where pp.POLAGANJE_TESTA_ID == polaganje.ID
                orderby po.POLAGANJE_PITANJE_ID, po.REDOSLIJED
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

            // =====================================================
            // 8. NOVO: UČITAVANJE AUTOSAVE ODGOVORA
            // =====================================================
            //
            // Čitamo sve odgovore koje je student prethodno
            // uspješno sačuvao tokom ovog pokušaja.
            //
            // Ako je student zatvorio browser i ponovo otvorio
            // test, odgovori ostaju dostupni.
            // =====================================================

            var sacuvaniOdgovori = await _dbContext.STUDENT_ODGOVORI
                .AsNoTracking()
                .Where(x =>
                    x.POLAGANJE_TESTA_ID == polaganje.ID)
                .ToListAsync();

            // =====================================================
            // 9. NOVO: SINGLE / MULTIPLE CHOICE ODGOVORI
            // =====================================================
            //
            // Ključ: ID pitanja konkretnog polaganja
            // Vrijednost: lista odabranih ID-eva odgovora
            //
            // SINGLE:   jedan ID
            // MULTIPLE: više ID-eva
            // =====================================================

            var sacuvaniIzbori = sacuvaniOdgovori
                .Where(x =>
                    x.TEST_PITANJE_ODGOVOR_ID.HasValue)
                .GroupBy(x => x.POLAGANJE_PITANJE_ID)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .Select(x => x.TEST_PITANJE_ODGOVOR_ID!.Value)
                        .Distinct()
                        .ToList()
                );

            // =====================================================
            // 10. NOVO: SAČUVANI ESEJSKI ODGOVORI
            // =====================================================
            //
            // Ključ: ID pitanja konkretnog polaganja
            // Vrijednost: posljednji sačuvani tekst eseja
            // =====================================================

            var sacuvaniEseji = sacuvaniOdgovori
                .Where(x =>
                    x.TEST_PITANJE_ODGOVOR_ID == null &&
                    x.ESSAY_ODGOVOR != null)
                .GroupBy(x => x.POLAGANJE_PITANJE_ID)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.DATUM_ODGOVORA)
                        .Select(x => x.ESSAY_ODGOVOR ?? "")
                        .FirstOrDefault() ?? ""
                );

            // Prosljeđujemo podatke Viewu.
            // U Take.cshtml ćemo ih koristiti za automatsko
            // označavanje prethodno sačuvanih odgovora.

            ViewBag.SacuvaniIzbori = sacuvaniIzbori;
            ViewBag.SacuvaniEseji = sacuvaniEseji;

            // =====================================================
            // 11. PRIPREMA PITANJA ZA VIEW
            // =====================================================

            var testPitanjaDict = testPitanja
                .ToDictionary(x => x.ID);

            var testOdgovoriDict = testOdgovori
                .ToDictionary(x => x.ID);

            var pitanjaVm = new List<TakeTestQuestionVM>();

            foreach (var pp in polaganjePitanja)
            {
                testPitanjaDict.TryGetValue(
                    pp.TEST_PITANJE_ID,
                    out var testPitanje);

                var pitanjeVm = new TakeTestQuestionVM
                {
                    PolaganjePitanjeId = pp.ID,
                    TestPitanjeId = pp.TEST_PITANJE_ID,

                    TekstPitanja =
                        testPitanje?.TEKST_PITANJA ?? "",

                    SlikaPutanja =
                        testPitanje?.SLIKA_PUTANJA,

                    SlikaNaziv =
                        testPitanje?.SLIKA_NAZIV,

                    TipPitanjaSifra =
                        testPitanje?.TipPitanja?.SIFRA ?? "",

                    Redoslijed = pp.REDOSLIJED,

                    Odgovori = new List<TakeTestAnswerVM>()
                };

                var odgovoriZaPitanje = polaganjeOdgovori
                    .Where(o =>
                        o.POLAGANJE_PITANJE_ID == pp.ID)
                    .OrderBy(o => o.REDOSLIJED)
                    .ToList();

                foreach (var po in odgovoriZaPitanje)
                {
                    testOdgovoriDict.TryGetValue(
                        po.TEST_PITANJE_ODGOVOR_ID,
                        out var testOdgovor);

                    pitanjeVm.Odgovori.Add(
                        new TakeTestAnswerVM
                        {
                            PolaganjeOdgovorId = po.ID,

                            TestPitanjeOdgovorId =
                                po.TEST_PITANJE_ODGOVOR_ID,

                            TekstOdgovora =
                                testOdgovor?.TEKST_ODGOVORA ?? "",

                            Redoslijed = po.REDOSLIJED
                        });
                }

                pitanjaVm.Add(pitanjeVm);
            }

            // =====================================================
            // 12. PRIPREMA GLAVNOG VIEW MODELA
            // =====================================================

            var model = new TakeTestVM
            {
                PolaganjeId = polaganje.ID,
                TestId = polaganje.TEST_ID,

                NazivTesta =
                    polaganje.Test?.NAZIV ?? "Test",

                Opis = polaganje.Test?.OPIS,

                VrijemeIsteka = polaganje.VRIJEME_ISTEKA,

                Pitanja = pitanjaVm,

                PredmetNaziv =
                    polaganje.Test?.Predmet?.NAZIV ?? ""
            };

            // =====================================================
            // 13. PRIKAZ TESTA
            // =====================================================

            return View(model);
        }


        private async Task GeneratePolaganjeQuestionsAsync(
            int polaganjeTestaId,
            int testId,
            string? randomPitanja,
            string? randomOdgovori)
        {
            var testPitanja = await _dbContext.TEST_PITANJA
                .Where(x => x.TEST_ID == testId)
                .ToListAsync();

            testPitanja = randomPitanja == "Y"
                ? testPitanja.OrderBy(x => Guid.NewGuid()).ToList()
                : testPitanja.OrderBy(x => x.REDOSLIJED).ToList();

            var polaganjePitanja = new List<PolaganjePitanja>();

            var redoslijedPitanja = 1;

            foreach (var testPitanje in testPitanja)
            {
                polaganjePitanja.Add(new PolaganjePitanja
                {
                    POLAGANJE_TESTA_ID = polaganjeTestaId,
                    TEST_PITANJE_ID = testPitanje.ID,
                    REDOSLIJED = redoslijedPitanja++,
                    DATUM_KREIRANJA = DateTime.Now
                });
            }

            _dbContext.POLAGANJE_PITANJA.AddRange(polaganjePitanja);
            await _dbContext.SaveChangesAsync();

            foreach (var polaganjePitanje in polaganjePitanja)
            {
                var testOdgovori = await _dbContext.TEST_PITANJE_ODGOVORI
                    .Where(x => x.TEST_PITANJE_ID == polaganjePitanje.TEST_PITANJE_ID)
                    .ToListAsync();

                testOdgovori = randomOdgovori == "Y"
                    ? testOdgovori.OrderBy(x => Guid.NewGuid()).ToList()
                    : testOdgovori.OrderBy(x => x.REDOSLIJED).ToList();

                var redoslijedOdgovora = 1;

                foreach (var testOdgovor in testOdgovori)
                {
                    _dbContext.POLAGANJE_ODGOVORI.Add(new PolaganjeOdgovori
                    {
                        POLAGANJE_PITANJE_ID = polaganjePitanje.ID,
                        TEST_PITANJE_ODGOVOR_ID = testOdgovor.ID,
                        REDOSLIJED = redoslijedOdgovora++
                    });
                }
            }

            await _dbContext.SaveChangesAsync();
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id)
        {
            var now = DateTime.Now;

            // =====================================================
            // 1. PRONALAZIMO STUDENTA I POLAGANJE
            // =====================================================

            var korisnik = await _dbContext.KORISNICI
                .FirstOrDefaultAsync(x => x.USER_ID == CurrentUserId);

            if (korisnik == null)
                return RedirectToAction(nameof(Index));

            var polaganje = await _dbContext.POLAGANJE_TESTA
                .Include(x => x.Test)
                .FirstOrDefaultAsync(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnik.ID);

            if (polaganje == null || polaganje.Test == null)
                return NotFound();

            // =====================================================
            // 2. PROVJERA AKTIVNOSTI DODJELE
            // =====================================================

            var dodjelaAktivna = await _dbContext.DODIJELJENI_TESTOVI
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ID == polaganje.DODIJELJENI_TEST_ID &&
                    x.KORISNIK_ID == korisnik.ID &&
                    x.AKTIVNO == "Y" &&
                    x.STATUS != "PONISTENO");

            if (!dodjelaAktivna)
            {
                TempData["ErrorMessage"] =
                    "Dodjela ovog testa više nije aktivna ili je poništena.";

                return RedirectToAction(nameof(Index));
            }

            // Već završeno polaganje ne obrađujemo ponovo.
            if (polaganje.STATUS != "IN_PROGRESS")
            {
                return RedirectToAction(
                    nameof(Result),
                    new { id = polaganje.ID });
            }

            // =====================================================
            // 3. NAČIN PREDAJE I ISTEK VREMENA
            // =====================================================

            var autoSubmitted =
                Request.Form["autoSubmitted"].ToString() == "Y";

            var vrijemeIsteklo =
                autoSubmitted ||
                now >= polaganje.VRIJEME_ISTEKA;

            // =====================================================
            // 4. PITANJA KONKRETNOG POLAGANJA
            // =====================================================

            var pitanja = await _dbContext.POLAGANJE_PITANJA
                .AsNoTracking()
                .Include(x => x.TestPitanje)
                    .ThenInclude(x => x.TipPitanja)
                .Where(x => x.POLAGANJE_TESTA_ID == polaganje.ID)
                .OrderBy(x => x.REDOSLIJED)
                .ToListAsync();

            var imaEsejskaPitanja = pitanja.Any(x =>
                x.TestPitanje != null &&
                x.TestPitanje.TipPitanja != null &&
                (x.TestPitanje.TipPitanja.SIFRA ?? "")
                    .Trim()
                    .ToUpper() == "ESSAY");

            // Dozvoljene opcije odgovora konkretnog polaganja.
            var polaganjeOdgovori = await (
                from pp in _dbContext.POLAGANJE_PITANJA
                join po in _dbContext.POLAGANJE_ODGOVORI
                    on pp.ID equals po.POLAGANJE_PITANJE_ID
                where pp.POLAGANJE_TESTA_ID == polaganje.ID
                select po
            )
            .AsNoTracking()
            .ToListAsync();

            // Originalne opcije odgovora iz testa.
            var testOdgovori = await (
                from tp in _dbContext.TEST_PITANJA
                join odg in _dbContext.TEST_PITANJE_ODGOVORI
                    on tp.ID equals odg.TEST_PITANJE_ID
                where tp.TEST_ID == polaganje.TEST_ID
                select odg
            )
            .AsNoTracking()
            .ToListAsync();

            // =====================================================
            // 5. TRANSAKCIJA ZA KONAČNU PREDAJU
            // =====================================================
            //
            // Ako bilo koji dio snimanja ne uspije,
            // prethodno sačuvani autosave odgovori
            // ostaju u bazi.
            //
            // Transakcija štiti konačnu predaju kao cjelinu.
            // =====================================================

            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            // =====================================================
            // 6. ZAŠTITA OD ISTOVREMENE DVOSTRUKE PREDAJE
            // =====================================================
            //
            // Uslovno ažuriranje zaključava red polaganja
            // u okviru transakcije.
            //
            // Ako je druga predaja već završila pokušaj,
            // ovaj zahtjev ga neće ponovo obrađivati.
            // =====================================================

            var preuzetoPolaganje = await _dbContext.POLAGANJE_TESTA
                .Where(x =>
                    x.ID == polaganje.ID &&
                    x.KORISNIK_ID == korisnik.ID &&
                    x.STATUS == "IN_PROGRESS")
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        x => x.DATUM_IZMJENE,
                        now));

            if (preuzetoPolaganje != 1)
            {
                await transaction.RollbackAsync();

                return RedirectToAction(
                    nameof(Result),
                    new { id = polaganje.ID });
            }

            // =====================================================
            // 7. UKLANJANJE PRIVREMENIH AUTOSAVE ODGOVORA
            // =====================================================
            //
            // Forma prilikom Submit() predstavlja posljednje
            // stanje svih pitanja u otvorenom browseru.
            //
            // Prethodne privremene odgovore zamjenjujemo
            // konačnim odgovorima iz forme.
            //
            // Brisanje je unutar iste transakcije.
            // =====================================================

            var stariOdgovori = await _dbContext.STUDENT_ODGOVORI
                .Where(x =>
                    x.POLAGANJE_TESTA_ID == polaganje.ID)
                .ToListAsync();

            if (stariOdgovori.Count > 0)
            {
                _dbContext.STUDENT_ODGOVORI
                    .RemoveRange(stariOdgovori);
            }

            decimal ostvareniBodovi = 0;
            decimal maxBodovi = 0;

            // =====================================================
            // 8. OBRADA I BODOVANJE ODGOVORA
            // =====================================================

            foreach (var pitanje in pitanja)
            {
                var testPitanje = pitanje.TestPitanje;

                if (testPitanje == null)
                    continue;

                maxBodovi += testPitanje.BODOVI;

                var tip = testPitanje.TipPitanja?.SIFRA?
                    .Trim()
                    .ToUpper() ?? "";

                var parcijalnoBodovanje =
                    (testPitanje.PARCIJALNO_BODOVANJE ?? "N")
                        .Trim()
                        .ToUpper() == "Y";

                // ================================================
                // ODGOVORI POSLANI IZ TAKE.CSHTML
                // ================================================

                var selectedKey = $"answers[{pitanje.ID}]";
                var essayKey = $"essayAnswers[{pitanje.ID}]";

                var odabraniOdgovori = Request.Form[selectedKey]
                    .Select(x =>
                        int.TryParse(x, out var value)
                            ? value
                            : 0)
                    .Where(x => x > 0)
                    .Distinct()
                    .ToList();

                var essayOdgovor =
                    Request.Form[essayKey].FirstOrDefault();

                // ================================================
                // PROVJERA DOZVOLJENIH OPCIJA
                // ================================================

                var dozvoljeniOdgovoriZaPitanje = polaganjeOdgovori
                    .Where(x =>
                        x.POLAGANJE_PITANJE_ID == pitanje.ID)
                    .Select(x =>
                        x.TEST_PITANJE_ODGOVOR_ID)
                    .ToList();

                var odgovoriZaPitanje = testOdgovori
                    .Where(x =>
                        dozvoljeniOdgovoriZaPitanje.Contains(x.ID))
                    .ToList();

                var tacniOdgovori = odgovoriZaPitanje
                    .Where(x => x.IS_TACAN == "Y")
                    .Select(x => x.ID)
                    .ToList();

                var validniOdabraniOdgovori = odabraniOdgovori
                    .Where(x =>
                        dozvoljeniOdgovoriZaPitanje.Contains(x))
                    .ToList();

                decimal bodoviZaPitanje = 0;

                // =================================================
                // 9. ESEJSKO PITANJE
                // =================================================

                if (tip == "ESSAY")
                {
                    _dbContext.STUDENT_ODGOVORI.Add(
                        new StudentOdgovor
                        {
                            POLAGANJE_TESTA_ID = polaganje.ID,
                            POLAGANJE_PITANJE_ID = pitanje.ID,

                            TEST_PITANJE_ODGOVOR_ID = null,

                            ESSAY_ODGOVOR = essayOdgovor,

                            IS_TACAN = null,
                            OSTVARENI_BODOVI = null,

                            DATUM_ODGOVORA = now
                        });

                    // Esej se ocjenjuje naknadno.
                    // Bodovi ostaju 0 do ocjene instruktora.
                    continue;
                }

                // =================================================
                // 10. SINGLE CHOICE
                // =================================================

                if (tip == "SINGLE_CHOICE" || tip == "SINGLE")
                {
                    var isCorrect =
                        validniOdabraniOdgovori.Count == 1 &&
                        tacniOdgovori.Count == 1 &&
                        validniOdabraniOdgovori.First() ==
                        tacniOdgovori.First();

                    if (isCorrect)
                    {
                        bodoviZaPitanje = testPitanje.BODOVI;
                    }
                }

                // =================================================
                // 11. MULTIPLE CHOICE
                // =================================================

                else if (tip == "MULTIPLE_CHOICE" || tip == "MULTIPLE")
                {
                    if (!parcijalnoBodovanje)
                    {
                        // Neodgovoreno pitanje ne može
                        // dobiti bodove.

                        var sveTacno =
                            validniOdabraniOdgovori.Count > 0 &&
                            validniOdabraniOdgovori
                                .OrderBy(x => x)
                                .SequenceEqual(
                                    tacniOdgovori.OrderBy(x => x));

                        if (sveTacno)
                        {
                            bodoviZaPitanje = testPitanje.BODOVI;
                        }
                    }
                    else
                    {
                        foreach (var odgovorId in validniOdabraniOdgovori)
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
                            bodoviZaPitanje = testPitanje.BODOVI;
                    }
                }

                // =================================================
                // 12. SNIMANJE KONAČNIH ODABRANIH ODGOVORA
                // =================================================

                foreach (var odgovorId in validniOdabraniOdgovori)
                {
                    var odgovor = odgovoriZaPitanje
                        .FirstOrDefault(x =>
                            x.ID == odgovorId);

                    var isTacan =
                        tacniOdgovori.Contains(odgovorId);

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

                    _dbContext.STUDENT_ODGOVORI.Add(
                        new StudentOdgovor
                        {
                            POLAGANJE_TESTA_ID = polaganje.ID,
                            POLAGANJE_PITANJE_ID = pitanje.ID,

                            TEST_PITANJE_ODGOVOR_ID = odgovorId,

                            ESSAY_ODGOVOR = null,

                            IS_TACAN = isTacan ? "Y" : "N",

                            OSTVARENI_BODOVI = bodoviZaOdgovor,

                            DATUM_ODGOVORA = now
                        });
                }

                ostvareniBodovi += bodoviZaPitanje;
            }

            // =====================================================
            // 13. IZRAČUN PROCENTA
            // =====================================================

            var procenat = maxBodovi > 0
                ? Math.Round(
                    (ostvareniBodovi / maxBodovi) * 100,
                    2)
                : 0;

            // =====================================================
            // 14. ZAVRŠETAK POLAGANJA
            // =====================================================

            polaganje.DATUM_ZAVRSETKA = now;
            polaganje.DATUM_IZMJENE = now;

            polaganje.OSTVARENI_BODOVI = ostvareniBodovi;
            polaganje.MAX_BODOVI = maxBodovi;

            // Y = automatsko predavanje putem timera
            // N = ručno predavanje

            polaganje.AUTO_SUBMITTED =
                autoSubmitted ? "Y" : "N";

            // =====================================================
            // 15. STATUS I OCJENJIVANJE
            // =====================================================

            if (imaEsejskaPitanja)
            {
                // Test s esejskim pitanjem uvijek
                // ide na ocjenjivanje instruktoru.

                polaganje.STATUS = "PENDING_REVIEW";

                polaganje.PROCENAT = null;
                polaganje.IS_PASSED = null;
            }
            else
            {
                // Test bez eseja može se odmah ocijeniti.

                polaganje.STATUS = vrijemeIsteklo
                    ? "TIME_EXPIRED"
                    : "SUBMITTED";

                polaganje.PROCENAT = procenat;

                polaganje.IS_PASSED =
                    procenat >= polaganje.Test.MIN_PROCENAT_PROLAZA
                        ? "Y"
                        : "N";
            }

            // =====================================================
            // 16. SNIMANJE I POTVRDA TRANSAKCIJE
            // =====================================================

            // Svi konačni odgovori i rezultat testa
            // snimaju se zajedno.

            await _dbContext.SaveChangesAsync();

            // Status dodjele (POLOZEN / NIJE_POLOZEN / ...)
            // u istoj transakciji.
            await _assignmentStatusService
                .OsvjeziStatusAsync(polaganje.DODIJELJENI_TEST_ID);

            await _dbContext.SaveChangesAsync();

            // Tek nakon uspješnog snimanja potvrđujemo
            // transakciju. Ako snimanje ne uspije,
            // transakcija se poništava.

            await transaction.CommitAsync();

            // =====================================================
            // 17. PRIKAZ REZULTATA
            // =====================================================

            return RedirectToAction(
                nameof(Result),
                new { id = polaganje.ID });
        }




        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAnswer(
            int polaganjeId,
            int polaganjePitanjeId,
            List<int>? selectedAnswerIds,
            string? essayAnswer)
        {
            var now = DateTime.Now;

            // =====================================================
            // 1. PROVJERA STUDENTA
            // =====================================================

            var korisnik = await _dbContext.KORISNICI
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.USER_ID == CurrentUserId);

            if (korisnik == null)
            {
                return Unauthorized();
            }

            // =====================================================
            // 2. PROVJERA POLAGANJA
            // =====================================================

            var polaganje = await _dbContext.POLAGANJE_TESTA
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.ID == polaganjeId &&
                    x.KORISNIK_ID == korisnik.ID);

            if (polaganje == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Polaganje nije pronađeno."
                });
            }

            if (polaganje.STATUS != "IN_PROGRESS" ||
                now >= polaganje.VRIJEME_ISTEKA)
            {
                return Conflict(new
                {
                    success = false,
                    message = "Vrijeme je isteklo ili je test već završen."
                });
            }

            // =====================================================
            // 3. PROVJERA AKTIVNOSTI DODJELE
            // =====================================================

            var dodjelaAktivna = await _dbContext.DODIJELJENI_TESTOVI
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ID == polaganje.DODIJELJENI_TEST_ID &&
                    x.KORISNIK_ID == korisnik.ID &&
                    x.AKTIVNO == "Y" &&
                    x.STATUS != "PONISTENO");

            if (!dodjelaAktivna)
            {
                return Conflict(new
                {
                    success = false,
                    message = "Dodjela testa više nije aktivna."
                });
            }

            // =====================================================
            // 4. PROVJERA PITANJA
            // =====================================================

            var pitanje = await _dbContext.POLAGANJE_PITANJA
                .AsNoTracking()
                .Include(x => x.TestPitanje)
                    .ThenInclude(x => x.TipPitanja)
                .FirstOrDefaultAsync(x =>
                    x.ID == polaganjePitanjeId &&
                    x.POLAGANJE_TESTA_ID == polaganjeId);

            if (pitanje?.TestPitanje == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Pitanje ne pripada ovom polaganju."
                });
            }

            var tip = (pitanje.TestPitanje.TipPitanja?.SIFRA ?? "")
                .Trim()
                .ToUpperInvariant();

            var isEssay = tip == "ESSAY";

            var isSingle =
                tip == "SINGLE_CHOICE" ||
                tip == "SINGLE";

            var isMultiple =
                tip == "MULTIPLE_CHOICE" ||
                tip == "MULTIPLE";

            if (!isEssay && !isSingle && !isMultiple)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Nepodržan tip pitanja."
                });
            }

            // =====================================================
            // 5. VALIDACIJA ODABRANIH ODGOVORA
            // =====================================================

            var odabraniIds = (selectedAnswerIds ?? new List<int>())
                .Where(x => x > 0)
                .Distinct()
                .ToList();

            if (!isEssay)
            {
                if (isSingle && odabraniIds.Count > 1)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Dozvoljen je samo jedan odgovor."
                    });
                }

                // Provjera da svaki odabrani odgovor
                // pripada upravo ovom pitanju i polaganju.

                var dozvoljeniIds = await _dbContext.POLAGANJE_ODGOVORI
                    .AsNoTracking()
                    .Where(x =>
                        x.POLAGANJE_PITANJE_ID == polaganjePitanjeId)
                    .Select(x => x.TEST_PITANJE_ODGOVOR_ID)
                    .ToListAsync();

                if (odabraniIds.Except(dozvoljeniIds).Any())
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Odabrani odgovor nije dozvoljen."
                    });
                }
            }

            // =====================================================
            // 6. TRANSAKCIJA
            // =====================================================
            //
            // Važno:
            //
            // SaveAnswer i Submit moraju koristiti
            // isto zaključavanje reda POLAGANJE_TESTA.
            //
            // Tako sprečavamo sljedeći problem:
            //
            // 1. AJAX započne snimanje odgovora.
            // 2. Student preda test.
            // 3. Zakašnjeli AJAX ponovo izmijeni odgovor.
            //
            // Transakcija traje do završetka snimanja.
            // =====================================================

            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            // =====================================================
            // 7. ZAKLJUČAVANJE POLAGANJA
            // =====================================================
            //
            // ExecuteUpdate izvršava SQL UPDATE nad redom
            // polaganja i drži zaključavanje do završetka
            // transakcije.
            //
            // Istu tehniku koristi ažurirani Submit().
            //
            // Ako je Submit već završio polaganje,
            // STATUS više neće biti IN_PROGRESS i
            // ovaj zahtjev neće ništa snimiti.
            // =====================================================

            var zakljucanoPolaganje =
                await _dbContext.POLAGANJE_TESTA
                    .Where(x =>
                        x.ID == polaganjeId &&
                        x.KORISNIK_ID == korisnik.ID &&
                        x.STATUS == "IN_PROGRESS")
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            x => x.DATUM_IZMJENE,
                            DateTime.Now));

            if (zakljucanoPolaganje != 1)
            {
                await transaction.RollbackAsync();

                return Conflict(new
                {
                    success = false,
                    message = "Test je već završen. Odgovor nije izmijenjen."
                });
            }

            // =====================================================
            // 8. PONOVNA PROVJERA VREMENA
            // =====================================================
            //
            // Između početne provjere i preuzimanja
            // zaključavanja moglo je proteći vrijeme.
            //
            // Zato vrijeme provjeravamo ponovo,
            // nakon što smo dobili zaključavanje.
            // =====================================================

            var vrijemeSnimanja = DateTime.Now;

            if (vrijemeSnimanja >= polaganje.VRIJEME_ISTEKA)
            {
                await transaction.RollbackAsync();

                return Conflict(new
                {
                    success = false,
                    message = "Vrijeme za polaganje je isteklo. Odgovor nije sačuvan."
                });
            }

            // =====================================================
            // 9. DOHVAT PRETHODNO SAČUVANIH ODGOVORA
            // =====================================================
            //
            // Svaki autosave predstavlja trenutno stanje
            // jednog konkretnog pitanja.
            //
            // SINGLE   -> jedan odabrani odgovor
            // MULTIPLE -> trenutni skup odgovora
            // ESSAY    -> trenutni tekst
            // =====================================================

            var postojeciOdgovori = await _dbContext.STUDENT_ODGOVORI
                .Where(x =>
                    x.POLAGANJE_TESTA_ID == polaganjeId &&
                    x.POLAGANJE_PITANJE_ID == polaganjePitanjeId)
                .ToListAsync();

            // =====================================================
            // 10. UKLANJANJE STARE VERZIJE ODGOVORA
            // =====================================================
            //
            // Ako je student ranije označio A, a sada C,
            // uklanjamo A i snimamo C.
            //
            // Za MULTIPLE brišemo raniji skup i snimamo
            // trenutno označene odgovore.
            //
            // Sve se odvija unutar jedne transakcije.
            // =====================================================

            if (postojeciOdgovori.Count > 0)
            {
                _dbContext.STUDENT_ODGOVORI
                    .RemoveRange(postojeciOdgovori);
            }

            // =====================================================
            // 11. ESEJSKI ODGOVOR
            // =====================================================

            if (isEssay)
            {
                if (!string.IsNullOrWhiteSpace(essayAnswer))
                {
                    _dbContext.STUDENT_ODGOVORI.Add(
                        new StudentOdgovor
                        {
                            POLAGANJE_TESTA_ID = polaganjeId,
                            POLAGANJE_PITANJE_ID = polaganjePitanjeId,

                            TEST_PITANJE_ODGOVOR_ID = null,
                            ESSAY_ODGOVOR = essayAnswer,

                            // Eseji se ocjenjuju naknadno.
                            IS_TACAN = null,
                            OSTVARENI_BODOVI = null,

                            DATUM_ODGOVORA = vrijemeSnimanja
                        });
                }

                // Ako je student obrisao sav tekst,
                // prethodni esejski odgovor ostaje obrisan.
            }
            else
            {
                // =================================================
                // 12. SINGLE / MULTIPLE CHOICE
                // =================================================

                foreach (var odgovorId in odabraniIds)
                {
                    _dbContext.STUDENT_ODGOVORI.Add(
                        new StudentOdgovor
                        {
                            POLAGANJE_TESTA_ID = polaganjeId,
                            POLAGANJE_PITANJE_ID = polaganjePitanjeId,

                            TEST_PITANJE_ODGOVOR_ID = odgovorId,
                            ESSAY_ODGOVOR = null,

                            // Bodovanje se radi pri završetku.
                            IS_TACAN = null,
                            OSTVARENI_BODOVI = null,

                            DATUM_ODGOVORA = vrijemeSnimanja
                        });
                }

                // Ako je student uklonio sve oznake,
                // prethodni odgovori ostaju obrisani.
            }

            // =====================================================
            // 13. SNIMANJE I POTVRDA TRANSAKCIJE
            // =====================================================
            //
            // Snimanje odgovora i zaključavanje polaganja
            // obrađuju se zajedno.
            //
            // Ako SaveChangesAsync ne uspije,
            // transakcija se neće potvrditi.
            // =====================================================

            await _dbContext.SaveChangesAsync();

            await transaction.CommitAsync();

            // =====================================================
            // 14. POTVRDA AUTOSAVEA
            // =====================================================

            return Json(new
            {
                success = true,
                polaganjePitanjeId,
                savedAt = vrijemeSnimanja.ToString("HH:mm:ss")
            });
        }


        public async Task<IActionResult> Result(int id)
        {
            var korisnik = await _dbContext.KORISNICI
                .FirstOrDefaultAsync(x => x.USER_ID == CurrentUserId);

            if (korisnik == null)
                return RedirectToAction(nameof(Index));

            var polaganje = await _dbContext.POLAGANJE_TESTA
                .Include(x => x.Test)
                    .ThenInclude(x => x.Predmet)
                .FirstOrDefaultAsync(x =>
                    x.ID == id &&
                    x.KORISNIK_ID == korisnik.ID);

            if (polaganje == null)
                return NotFound();

            return View(polaganje);
        }
    }
}