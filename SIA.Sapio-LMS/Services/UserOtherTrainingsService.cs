
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio_LMS.Models;

namespace SIA.Sapio_LMS.Services
{
    public class UserOtherTrainingsService
    {
        private readonly ApplicationDbContext _dbContext;

        public UserOtherTrainingsService(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<UserOtherTrainingsVM> GetForKorisnikAsync(int korisnikId, UserTrainingMatrixVM? v3Matrix)
        {
            var now = DateTime.Now;
            var danas = now.Date;

            var model = new UserOtherTrainingsVM
            {
                KorisnikId = korisnikId
            };

            // =====================================================
            // 1. PREDMETI IZ PRIMARNE V3 MATRICE
            // =====================================================
            // V3 koristimo ISKLJUČIVO za izuzimanje predmeta.
            // Ne koristimo V3 za računanje važenja ostalih obuka.
            // =====================================================

            var v3PredmetIds = v3Matrix?.Predmeti?
                .Select(x => x.PredmetId)
                .ToHashSet() ?? new HashSet<int>();

            // =====================================================
            // 2. PREDMETI IZ AKTIVNE CUSTOM MATRICE
            // =====================================================

            var customPredmetIds = await _dbContext.KORISNIK_PREDMETI
                .AsNoTracking()
                .Where(x =>
                    x.KORISNIK_ID == korisnikId &&
                    x.AKTIVNO == "Y")
                .Select(x => x.PREDMET_ID)
                .ToListAsync();

            var iskljuceniPredmeti = v3PredmetIds
                .Union(customPredmetIds)
                .ToHashSet();

            // =====================================================
            // 3. SVE LMS DODJELE KORISNIKA
            // =====================================================

            var dodjele = await _dbContext.DODIJELJENI_TESTOVI
                .AsNoTracking()
                .Where(x => x.KORISNIK_ID == korisnikId)
                .Select(x => new
                {
                    x.ID,
                    x.TEST_ID,
                    x.DATUM_DODJELE,
                    x.ROK_ZA_POLAGANJE,
                    x.AKTIVNO,
                    PredmetId = x.TEST.PREDMET_ID
                })
                .ToListAsync();

            // Izuzimanje V3 i Custom predmeta radimo u memoriji,
            // nakon SQL upita, da izbjegnemo OPENJSON / WITH problem.

            // Predmeti koji su aktivni u Ostaloj matrici korisnika.
            var aktivniOstaliPredmetIds = await _dbContext.OSTALE_OBUKE_MATRICA
                .AsNoTracking()
                .Where(x =>
                    x.KORISNIK_ID == korisnikId &&
                    x.AKTIVNO == "Y")
                .Select(x => x.PREDMET_ID)
                .ToListAsync();

            var aktivniOstaliSet = aktivniOstaliPredmetIds.ToHashSet();

            // Prikazujemo isključivo aktivne Ostale obuke,
            // koje trenutno nisu u V3 ili Custom matrici.
            var ostaleDodjele = dodjele
                .Where(x =>
                    aktivniOstaliSet.Contains(x.PredmetId) &&
                    !iskljuceniPredmeti.Contains(x.PredmetId))
                .ToList();

            if (ostaleDodjele.Count == 0)
                return model;

            // =====================================================
            // 4. PODACI O PREDMETIMA
            // =====================================================
            // Koristimo SQL EXISTS umjesto Contains nad lokalnom
            // listom, radi kompatibilnosti s našom SQL bazom.
            // =====================================================

            var predmetiInfo = await _dbContext.PREDMETI
                .AsNoTracking()
                .Where(p =>
                    _dbContext.DODIJELJENI_TESTOVI.Any(d =>
                        d.KORISNIK_ID == korisnikId &&
                        d.TEST.PREDMET_ID == p.ID))
                .Select(p => new
                {
                    p.ID,
                    p.NAZIV,
                    p.AKTIVNO,
                    p.TRAJANJE_OBUKE_ID
                })
                .ToListAsync();

            var predmetiPoId = predmetiInfo
                .ToDictionary(x => x.ID);

            // =====================================================
            // 5. ŠIFRARNIK TRAJANJA OBUKE
            // =====================================================

            var trajanjaObuka = await _dbContext.TRAJANJE_OBUKE
                .AsNoTracking()
                .ToDictionaryAsync(
                    x => x.ID,
                    x => x.VRIJEDNOST_MJ);

            // =====================================================
            // 6. KLASE TESTOVA
            // =====================================================

            var klase = await _dbContext.TEST_KLASE
                .AsNoTracking()
                .Where(x =>
                    x.AKTIVNO == "Y" &&
                    (x.SIFRA == "STICANJE" ||
                     x.SIFRA == "OBNOVA"))
                .Select(x => new
                {
                    x.ID,
                    x.SIFRA
                })
                .ToListAsync();

            var klasaSticanjeId = klase
                .Where(x => x.SIFRA == "STICANJE")
                .Select(x => (int?)x.ID)
                .FirstOrDefault();

            var klasaObnovaId = klase
                .Where(x => x.SIFRA == "OBNOVA")
                .Select(x => (int?)x.ID)
                .FirstOrDefault();

            // =====================================================
            // 7. SVA POLAGANJA KORISNIKA
            // =====================================================
            // Povezujemo ih s predmetom direktno preko TESTOVI.
            //
            // Za status konkretne posljednje dodjele dodatno
            // koristimo DODIJELJENI_TEST_ID.
            // =====================================================

            var svaPolaganja = await _dbContext.POLAGANJE_TESTA
                .AsNoTracking()
                .Where(x => x.KORISNIK_ID == korisnikId)
                .Select(x => new
                {
                    x.ID,
                    x.DODIJELJENI_TEST_ID,
                    PredmetId = x.Test.PREDMET_ID,
                    x.DATUM_POCETKA,
                    x.DATUM_ZAVRSETKA,
                    x.VRIJEME_ISTEKA,
                    x.STATUS,
                    x.IS_PASSED,
                    x.PROCENAT
                })
                .ToListAsync();

            // =====================================================
            // 8. GRUPISANJE OSTALIH POLAGANJA PO PREDMETIMA
            // =====================================================

            foreach (var grupa in ostaleDodjele
                .GroupBy(x => x.PredmetId)
                .OrderBy(x =>
                    predmetiPoId.TryGetValue(x.Key, out var p)
                        ? p.NAZIV
                        : ""))
            {
                var predmetId = grupa.Key;

                if (!predmetiPoId.TryGetValue(predmetId, out var predmet))
                    continue;

                var dodjelePredmeta = grupa
                    .OrderByDescending(x => x.DATUM_DODJELE)
                    .ThenByDescending(x => x.ID)
                    .ToList();

                var pokusajiPredmeta = svaPolaganja
                    .Where(x => x.PredmetId == predmetId)
                    .ToList();

                var zavrseniPokusaji = pokusajiPredmeta
                    .Where(x =>
                        x.STATUS != "CANCELLED" &&
                        x.DATUM_ZAVRSETKA.HasValue)
                    .ToList();

                var posljednjaDodjela = dodjelePredmeta.First();

                var pokusajiPosljednjeDodjele = pokusajiPredmeta
                    .Where(x =>
                        x.DODIJELJENI_TEST_ID == posljednjaDodjela.ID)
                    .ToList();

                // -------------------------------------------------
                // 8.1. HISTORIJSKI PODACI
                // -------------------------------------------------

                var item = new UserOtherTrainingItemVM
                {
                    PredmetId = predmetId,
                    NazivPredmeta = predmet.NAZIV,
                    PredmetAktivan = predmet.AKTIVNO == "Y",

                    BrojDodjela = dodjelePredmeta.Count,

                    BrojPokusaja = pokusajiPredmeta
                        .Count(x => x.STATUS != "CANCELLED"),

                    PosljednjaDodjela = posljednjaDodjela.DATUM_DODJELE,

                    PosljednjePolaganje = zavrseniPokusaji
                        .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                        .ThenByDescending(x => x.ID)
                        .Select(x => x.DATUM_ZAVRSETKA)
                        .FirstOrDefault(),

                    NajboljiProcenat = zavrseniPokusaji
                        .Where(x => x.PROCENAT.HasValue)
                        .Select(x => x.PROCENAT)
                        .DefaultIfEmpty()
                        .Max(),

                    ImaPolozenTest = pokusajiPredmeta.Any(x =>
                        x.STATUS != "CANCELLED" &&
                        x.IS_PASSED == "Y"),

                    LmsDodjelaId = posljednjaDodjela.ID,
                    LmsTestId = posljednjaDodjela.TEST_ID,
                    LmsRokZaPolaganje = posljednjaDodjela.ROK_ZA_POLAGANJE
                };

                // -------------------------------------------------
                // 8.2. TRAJANJE OBUKE
                // -------------------------------------------------

                if (predmet.TRAJANJE_OBUKE_ID.HasValue &&
                    trajanjaObuka.TryGetValue(
                        predmet.TRAJANJE_OBUKE_ID.Value,
                        out var trajanjeMjeseci))
                {
                    item.TrajanjeObukeMjeseci = trajanjeMjeseci;
                }

                // -------------------------------------------------
                // 8.3. POSLJEDNJE USPJEŠNO ZAVRŠENO POLAGANJE
                // -------------------------------------------------
                //
                // Ovaj datum je osnova za važenje obuke.
                // Raniji uspješni rezultati ostaju u historiji,
                // ali ne određuju trajno važenje obuke.
                // -------------------------------------------------

                var posljednjeUspjesno = zavrseniPokusaji
                    .Where(x => x.IS_PASSED == "Y")
                    .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                    .ThenByDescending(x => x.ID)
                    .FirstOrDefault();

                item.DatumPosljednjeUspjesneObuke =
                    posljednjeUspjesno?.DATUM_ZAVRSETKA?.Date;

                // -------------------------------------------------
                // 8.4. VAŽENJE OBUKE
                // -------------------------------------------------

                if (item.ImaPolozenTest &&
                    !item.DatumPosljednjeUspjesneObuke.HasValue)
                {
                    // Postoji rezultat označen kao položen,
                    // ali nemamo datum završetka.
                    // Ne donosimo pretpostavku o isteku.

                    item.StatusObuke = "Nepotpuna LMS evidencija";
                }
                else if (!item.DatumPosljednjeUspjesneObuke.HasValue)
                {
                    item.StatusObuke = "Nema položene obuke";
                    item.PreporucenaKlasaTesta = "STICANJE";
                }
                else if (!item.TrajanjeObukeMjeseci.HasValue ||
                         item.TrajanjeObukeMjeseci.Value < 0)
                {
                    item.StatusObuke = "Trajanje nije definisano";
                }
                else if (item.TrajanjeObukeMjeseci.Value == 0)
                {
                    item.NeogranicenoVazenje = true;
                    item.StatusObuke = "Važeća obuka";
                }
                else
                {
                    var datumVaziDo =
                        item.DatumPosljednjeUspjesneObuke.Value
                            .AddMonths(item.TrajanjeObukeMjeseci.Value);

                    item.DatumVaziDo = datumVaziDo;

                    item.DanaDoIsteka =
                        (datumVaziDo.Date - danas).Days;

                    if (item.DanaDoIsteka.Value < 0)
                    {
                        item.StatusObuke = "Obuka istekla";
                        item.PreporucenaKlasaTesta = "STICANJE";
                    }
                    else if (item.DanaDoIsteka.Value <= 60)
                    {
                        item.StatusObuke = "Uskoro ističe";
                        item.PreporucenaKlasaTesta = "OBNOVA";
                    }
                    else
                    {
                        item.StatusObuke = "Važeća obuka";
                    }
                }

                // -------------------------------------------------
                // 8.5. STATUS POSLJEDNJE LMS DODJELE
                // -------------------------------------------------

                if (posljednjaDodjela.AKTIVNO != "Y")
                {
                    item.LmsStatus = "Neaktivna dodjela";
                }
                else if (pokusajiPosljednjeDodjele.Any(x =>
                             x.STATUS != "CANCELLED" &&
                             x.IS_PASSED == "Y"))
                {
                    item.LmsStatus = "Položen u LMS-u";
                }
                else if (pokusajiPosljednjeDodjele.Any(x =>
                             x.STATUS == "IN_PROGRESS" &&
                             x.VRIJEME_ISTEKA >= now))
                {
                    item.LmsStatus = "Polaganje u toku";
                }
                else if (pokusajiPosljednjeDodjele.Any(x =>
                             x.STATUS == "PENDING_REVIEW"))
                {
                    item.LmsStatus = "Na ocjenjivanju";
                }
                else if (posljednjaDodjela.ROK_ZA_POLAGANJE.HasValue &&
                         posljednjaDodjela.ROK_ZA_POLAGANJE.Value < now)
                {
                    item.LmsStatus = "Rok testa istekao";
                }
                else if (pokusajiPosljednjeDodjele.Any(x =>
                             x.STATUS != "CANCELLED" &&
                             x.IS_PASSED == "N"))
                {
                    item.LmsStatus = "Nije položen u LMS-u";
                }
                else
                {
                    item.LmsStatus = "Test dodijeljen";
                }

                // -------------------------------------------------
                // 8.6. ODLUKA O PRIKAZU DUGMETA
                // -------------------------------------------------

                if (!string.IsNullOrWhiteSpace(
                        item.PreporucenaKlasaTesta))
                {
                    if (!item.PredmetAktivan)
                    {
                        item.RazlogNemoguceDodjele =
                            "Predmet nije aktivan.";
                    }
                    else
                    {
                        // Provjera svih dodjela ovog predmeta.

                        var imaVazecuDodjelu = dodjelePredmeta.Any(x =>
                            x.AKTIVNO == "Y" &&
                            (
                                !x.ROK_ZA_POLAGANJE.HasValue ||
                                x.ROK_ZA_POLAGANJE.Value >= now
                            ));

                        var imaNerijesenoPolaganje =
                            pokusajiPredmeta.Any(x =>
                                (
                                    x.STATUS == "IN_PROGRESS" &&
                                    x.VRIJEME_ISTEKA >= now
                                ) ||
                                x.STATUS == "PENDING_REVIEW");

                        if (imaVazecuDodjelu)
                        {
                            item.RazlogNemoguceDodjele =
                                "Korisnik već ima aktivnu dodjelu testa " +
                                "za ovaj predmet.";
                        }
                        else if (imaNerijesenoPolaganje)
                        {
                            item.RazlogNemoguceDodjele =
                                "Postoji polaganje u toku ili pokušaj " +
                                "koji čeka ocjenjivanje.";
                        }
                        else
                        {
                            // Nova ručna dodjela je poslovno opravdana.

                            item.PrikaziDugmeDodjele = true;

                            item.PotrebnaIntervencijaAdmina =
                                dodjelePredmeta.Any(x =>
                                    x.AKTIVNO == "Y" &&
                                    x.ROK_ZA_POLAGANJE.HasValue &&
                                    x.ROK_ZA_POLAGANJE.Value < now);

                            // Prvo mora biti definisano trajanje,
                            // kako bismo kasnije mogli pratiti obuku.

                            if (!item.TrajanjeObukeMjeseci.HasValue ||
                                item.TrajanjeObukeMjeseci.Value < 0)
                            {
                                item.RazlogNemoguceDodjele =
                                    "Za predmet nije definisano validno " +
                                    "trajanje obuke.";
                            }
                            else
                            {
                                int? trazenaKlasaId =
                                    item.PreporucenaKlasaTesta == "STICANJE"
                                        ? klasaSticanjeId
                                        : klasaObnovaId;

                                if (!trazenaKlasaId.HasValue)
                                {
                                    item.RazlogNemoguceDodjele =
                                        "Klasa testa " +
                                        item.PreporucenaKlasaTesta +
                                        " nije pronađena ili nije aktivna.";
                                }
                                else
                                {
                                    // SQL upit koristi konkretan PredmetId.
                                    // Nema Contains lokalne liste u EF upitu.

                                    var postojiValidanTest =
                                        await _dbContext.TESTOVI
                                            .AsNoTracking()
                                            .AnyAsync(x =>
                                                x.PREDMET_ID == predmetId &&
                                                x.TEST_KLASA_ID == trazenaKlasaId.Value &&
                                                x.AKTIVNO == "Y" &&
                                                x.STATUS == "ACTIVE" &&
                                                x.DATUM_OD <= now &&
                                                x.DATUM_DO >= now);

                                    if (!postojiValidanTest)
                                    {
                                        item.RazlogNemoguceDodjele =
                                            $"Za predmet '{item.NazivPredmeta}' " +
                                            $"trenutno ne postoji aktivan i validan " +
                                            $"test klase {item.PreporucenaKlasaTesta}.";
                                    }
                                    else
                                    {
                                        item.MozeRucnaDodjela = true;
                                        item.RazlogNemoguceDodjele = null;
                                    }
                                }
                            }
                        }
                    }
                }

                model.Predmeti.Add(item);
            }

            return model;
        }
    }
}
