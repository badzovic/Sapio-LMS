
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio_LMS.Models;

namespace SIA.Sapio_LMS.Services
{
    public class UserCustomTrainingMatrixService
    {
        private readonly ApplicationDbContext _dbContext;

        public UserCustomTrainingMatrixService(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<UserCustomTrainingMatrixVM> GetForKorisnikAsync(int korisnikId, UserTrainingMatrixVM? v3Matrix)
        {
            var now = DateTime.Now;
            var danas = now.Date;

            var model = new UserCustomTrainingMatrixVM
            {
                KorisnikId = korisnikId
            };

            // =====================================================
            // 1. KORISNIK
            // =====================================================

            var korisnik = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(x => x.ID == korisnikId)
                .Select(x => new
                {
                    x.IME,
                    x.PREZIME
                })
                .FirstOrDefaultAsync();

            if (korisnik == null)
                return model;

            model.ImePrezime =
                $"{korisnik.IME} {korisnik.PREZIME}".Trim();

            // =====================================================
            // 2. AKTIVNA CUSTOM MATRICA
            // =====================================================

            var customPredmeti = await _dbContext.KORISNIK_PREDMETI
                .AsNoTracking()
                .Where(x =>
                    x.KORISNIK_ID == korisnikId &&
                    x.AKTIVNO == "Y")
                .OrderBy(x => x.PREDMET.NAZIV)
                .Select(x => new
                {
                    x.ID,
                    x.PREDMET_ID,
                    NazivPredmeta = x.PREDMET.NAZIV,
                    PredmetAktivan = x.PREDMET.AKTIVNO == "Y",
                    x.PREDMET.TRAJANJE_OBUKE_ID,
                    x.DATUM_DODJELE,
                    x.NAPOMENA,
                    x.POCETNO_STANJE,
                    x.POCETNI_DATUM_OBUKE
                })
                .ToListAsync();

            // V3 matricu koristimo samo za izuzimanje predmeta
            // koji već pripadaju primarnoj matrici.
            // Važenje Custom obuke NE računamo iz V3.

            var v3PredmetIds = v3Matrix?.Predmeti?
                .Select(x => x.PredmetId)
                .ToHashSet() ?? new HashSet<int>();

            var predmetiZaPrikaz = customPredmeti
                .Where(x => !v3PredmetIds.Contains(x.PREDMET_ID))
                .ToList();

            if (predmetiZaPrikaz.Count == 0)
                return model;

            //var predmetIds = predmetiZaPrikaz
            //    .Select(x => x.PREDMET_ID)
            //    .Distinct()
            //    .ToList();

            // =====================================================
            // 3. ŠIFRARNIK TRAJANJA OBUKA
            // =====================================================

            var trajanjaObuka = await _dbContext.TRAJANJE_OBUKE
                .AsNoTracking()
                .ToDictionaryAsync(
                    x => x.ID,
                    x => x.VRIJEDNOST_MJ);

            // =====================================================
            // 4. KLASE TESTOVA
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
            // 5. SVE DODJELE ZA CUSTOM PREDMETE
            // =====================================================
            // Učitavamo ih zajedno kako ne bismo za svaki
            // predmet izvršavali poseban upit.
            // =====================================================

            var sveDodjele = await _dbContext.DODIJELJENI_TESTOVI
                 .AsNoTracking()
                 .Where(x =>
                     x.KORISNIK_ID == korisnikId &&
                     _dbContext.KORISNIK_PREDMETI.Any(kp =>
                         kp.KORISNIK_ID == korisnikId &&
                         kp.AKTIVNO == "Y" &&
                         kp.PREDMET_ID == x.TEST.PREDMET_ID))
                 .Select(x => new
                 {
                     x.ID,
                     x.TEST_ID,
                     PredmetId = x.TEST.PREDMET_ID,
                     x.DATUM_DODJELE,
                     x.ROK_ZA_POLAGANJE,
                     x.AKTIVNO
                 })
                 .ToListAsync();

            // =====================================================
            // 6. SVA LMS POLAGANJA ZA OVE PREDMETE
            // =====================================================
            // Historiju uspješnih polaganja gledamo na nivou
            // korisnika i predmeta, ne samo posljednje dodjele.
            // =====================================================

            var svaPolaganja = await _dbContext.POLAGANJE_TESTA
                 .AsNoTracking()
                 .Where(x =>
                     x.KORISNIK_ID == korisnikId &&
                     _dbContext.KORISNIK_PREDMETI.Any(kp =>
                         kp.KORISNIK_ID == korisnikId &&
                         kp.AKTIVNO == "Y" &&
                         kp.PREDMET_ID == x.Test.PREDMET_ID))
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
            // 7. VALIDNI TESTOVI ZA RUČNU DODJELU
            // =====================================================

            var validniTestovi = await _dbContext.TESTOVI
                .AsNoTracking()
                .Where(x =>
                    _dbContext.KORISNIK_PREDMETI.Any(kp =>
                        kp.KORISNIK_ID == korisnikId &&
                        kp.AKTIVNO == "Y" &&
                        kp.PREDMET_ID == x.PREDMET_ID) &&
                    x.AKTIVNO == "Y" &&
                    x.STATUS == "ACTIVE" &&
                    x.DATUM_OD <= now &&
                    x.DATUM_DO >= now)
                .Select(x => new
                {
                    x.PREDMET_ID,
                    x.TEST_KLASA_ID
                })
                .ToListAsync();

            // =====================================================
            // 8. OBRADA SVAKOG CUSTOM PREDMETA
            // =====================================================

            foreach (var predmet in predmetiZaPrikaz)
            {
                var item = new UserCustomTrainingMatrixItemVM
                {
                    ID = predmet.ID,
                    PredmetId = predmet.PREDMET_ID,
                    NazivPredmeta = predmet.NazivPredmeta,
                    PredmetAktivan = predmet.PredmetAktivan,
                    DatumDodjele = predmet.DATUM_DODJELE,
                    Napomena = predmet.NAPOMENA,

                    PocetnoStanje = predmet.POCETNO_STANJE,
                    PocetniDatumObuke = predmet.POCETNI_DATUM_OBUKE
                };

                // -----------------------------------------------
                // 8.1. TRAJANJE OBUKE
                // -----------------------------------------------

                if (predmet.TRAJANJE_OBUKE_ID.HasValue &&
                    trajanjaObuka.TryGetValue(
                        predmet.TRAJANJE_OBUKE_ID.Value,
                        out var mjeseci))
                {
                    item.TrajanjeObukeMjeseci = mjeseci;
                }

                // -----------------------------------------------
                // 8.2. LMS DODJELE I POLAGANJA PREDMETA
                // -----------------------------------------------

                var dodjelePredmeta = sveDodjele
                    .Where(x => x.PredmetId == predmet.PREDMET_ID)
                    .OrderByDescending(x => x.DATUM_DODJELE)
                    .ThenByDescending(x => x.ID)
                    .ToList();

                var polaganjaPredmeta = svaPolaganja
                    .Where(x => x.PredmetId == predmet.PREDMET_ID)
                    .ToList();

                // -----------------------------------------------
                // 8.3. POSLJEDNJE USPJEŠNO LMS POLAGANJE
                // -----------------------------------------------
                //
                // Gledamo SVA uspješna polaganja predmeta.
                // Neuspješni pokušaji ne produžavaju važenje.
                // -----------------------------------------------

                var posljednjeUspjesnoPolaganje = polaganjaPredmeta
                    .Where(x =>
                        x.IS_PASSED == "Y" &&
                        x.DATUM_ZAVRSETKA.HasValue)
                    .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                    .ThenByDescending(x => x.ID)
                    .FirstOrDefault();

                DateTime? datumLms = posljednjeUspjesnoPolaganje
                    ?.DATUM_ZAVRSETKA?.Date;

                // -----------------------------------------------
                // 8.4. INICIJALNI DATUM OBUKE
                // -----------------------------------------------

                DateTime? inicijalniDatum =
                    predmet.POCETNO_STANJE == "IMA_VAZECU"
                        ? predmet.POCETNI_DATUM_OBUKE?.Date
                        : null;

                // -----------------------------------------------
                // 8.5. ODREĐIVANJE MJERODAVNOG DATUMA
                // -----------------------------------------------
                //
                // Uzimamo noviji pouzdan datum:
                // - inicijalna evidencija administratora
                // - posljednje uspješno LMS polaganje
                //
                // Inicijalni datum u bazi ne mijenjamo.
                // -----------------------------------------------

                if (datumLms.HasValue &&
                    (!inicijalniDatum.HasValue ||
                     datumLms.Value >= inicijalniDatum.Value))
                {
                    item.DatumPosljednjeObuke = datumLms.Value;
                    item.IzvorEvidencije = "LMS polaganje";
                }
                else if (inicijalniDatum.HasValue)
                {
                    item.DatumPosljednjeObuke = inicijalniDatum.Value;
                    item.IzvorEvidencije = "Početna evidencija";
                }

                // -----------------------------------------------
                // 8.6. RAČUNANJE VAŽENJA OBUKE
                // -----------------------------------------------

                if (!item.DatumPosljednjeObuke.HasValue)
                {
                    if (item.PocetnoStanje == "NEMA_VAZECU")
                    {
                        item.StatusObuke = "Nema važeću obuku";
                        item.PreporucenaKlasaTesta = "STICANJE";
                    }
                    else
                    {
                        item.StatusObuke = "Nepoznato";
                    }
                }
                else if (!item.TrajanjeObukeMjeseci.HasValue ||
                         item.TrajanjeObukeMjeseci.Value < 0)
                {
                    item.StatusObuke = "Trajanje nije definisano";
                }
                else if (item.TrajanjeObukeMjeseci.Value == 0)
                {
                    // Neograničeno važenje.
                    item.NeogranicenoVazenje = true;
                    item.StatusObuke = "Važeća obuka";
                }
                else
                {
                    var datumVaziDo = item.DatumPosljednjeObuke.Value
                        .Date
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

                // -----------------------------------------------
                // 8.7. POSLJEDNJA LMS DODJELA
                // -----------------------------------------------

                var posljednjaDodjela = dodjelePredmeta
                    .FirstOrDefault();

                if (posljednjaDodjela != null)
                {
                    item.LmsDodjelaId = posljednjaDodjela.ID;
                    item.LmsTestId = posljednjaDodjela.TEST_ID;

                    item.LmsDatumDodjele =
                        posljednjaDodjela.DATUM_DODJELE;

                    item.LmsRokZaPolaganje =
                        posljednjaDodjela.ROK_ZA_POLAGANJE;

                    // Pokušaji samo ove dodjele.
                    var pokusaji = polaganjaPredmeta
                        .Where(x =>
                            x.DODIJELJENI_TEST_ID ==
                            posljednjaDodjela.ID)
                        .OrderByDescending(x => x.DATUM_POCETKA)
                        .ThenByDescending(x => x.ID)
                        .ToList();

                    item.LmsBrojPokusaja = pokusaji
                        .Count(x => x.STATUS != "CANCELLED");

                    item.LmsNajboljiProcenat = pokusaji
                        .Where(x =>
                            x.STATUS != "CANCELLED" &&
                            x.PROCENAT.HasValue)
                        .Select(x => x.PROCENAT)
                        .DefaultIfEmpty()
                        .Max();

                    item.LmsDatumPolaganja = pokusaji
                        .Where(x => x.DATUM_ZAVRSETKA.HasValue)
                        .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                        .Select(x => x.DATUM_ZAVRSETKA)
                        .FirstOrDefault();

                    // Status posljednje LMS dodjele.
                    if (posljednjaDodjela.AKTIVNO != "Y")
                    {
                        item.LmsStatus = "Neaktivna dodjela";
                    }
                    else if (pokusaji.Any(x => x.IS_PASSED == "Y"))
                    {
                        item.LmsStatus = "Položen u LMS-u";
                    }
                    else if (pokusaji.Any(x =>
                                 x.STATUS == "IN_PROGRESS" &&
                                 x.VRIJEME_ISTEKA >= now))
                    {
                        item.LmsStatus = "Polaganje u toku";
                    }
                    else if (pokusaji.Any(x =>
                                 x.STATUS == "PENDING_REVIEW"))
                    {
                        item.LmsStatus = "Na ocjenjivanju";
                    }
                    else if (
                        posljednjaDodjela.ROK_ZA_POLAGANJE.HasValue &&
                        posljednjaDodjela.ROK_ZA_POLAGANJE.Value < now)
                    {
                        item.LmsStatus = "Rok testa istekao";
                    }
                    else if (pokusaji.Any(x => x.IS_PASSED == "N"))
                    {
                        item.LmsStatus = "Nije položen u LMS-u";
                    }
                    else
                    {
                        item.LmsStatus = "Test dodijeljen";
                    }
                }

                // -----------------------------------------------
                // 8.8. TREBA LI PRIKAZATI DUGME ZA DODJELU?
                // -----------------------------------------------

                if (string.IsNullOrWhiteSpace(
                        item.PreporucenaKlasaTesta))
                {
                    model.Predmeti.Add(item);
                    continue;
                }

                if (!item.PredmetAktivan)
                {
                    item.RazlogNemoguceDodjele =
                        "Predmet nije aktivan.";

                    model.Predmeti.Add(item);
                    continue;
                }

                // Važeća aktivna dodjela blokira novo dugme.
                // Istekla dodjela ne blokira.

                var imaVazecuDodjelu = dodjelePredmeta.Any(x =>
                    x.AKTIVNO == "Y" &&
                    (
                        !x.ROK_ZA_POLAGANJE.HasValue ||
                        x.ROK_ZA_POLAGANJE.Value >= now
                    ));

                if (imaVazecuDodjelu)
                {
                    item.RazlogNemoguceDodjele =
                        "Korisnik već ima aktivnu dodjelu testa " +
                        "za ovaj predmet.";

                    model.Predmeti.Add(item);
                    continue;
                }

                // Polaganje u toku ili na ocjenjivanju
                // blokira novu dodjelu.

                var imaNerijesenoPolaganje = polaganjaPredmeta.Any(x =>
                    (
                        x.STATUS == "IN_PROGRESS" &&
                        x.VRIJEME_ISTEKA >= now
                    ) ||
                    x.STATUS == "PENDING_REVIEW");

                if (imaNerijesenoPolaganje)
                {
                    item.RazlogNemoguceDodjele =
                        "Korisnik ima polaganje u toku ili " +
                        "pokušaj koji čeka ocjenjivanje.";

                    model.Predmeti.Add(item);
                    continue;
                }

                // Prikaz dugmeta je sada dozvoljen,
                // nezavisno od dostupnosti validnog testa.

                item.PrikaziDugmeDodjele = true;

                item.PotrebnaIntervencijaAdmina =
                    dodjelePredmeta.Any(x =>
                        x.AKTIVNO == "Y" &&
                        x.ROK_ZA_POLAGANJE.HasValue &&
                        x.ROK_ZA_POLAGANJE.Value < now);

                // -----------------------------------------------
                // 8.9. PROVJERA TRAJANJA OBUKE
                // -----------------------------------------------

                if (!item.TrajanjeObukeMjeseci.HasValue ||
                    item.TrajanjeObukeMjeseci.Value < 0)
                {
                    item.RazlogNemoguceDodjele =
                        "Predmet nema definisano validno trajanje obuke.";

                    model.Predmeti.Add(item);
                    continue;
                }

                // -----------------------------------------------
                // 8.10. PROVJERA KLASE TESTA
                // -----------------------------------------------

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

                    model.Predmeti.Add(item);
                    continue;
                }

                // -----------------------------------------------
                // 8.11. PROVJERA VALIDNOG TESTA
                // -----------------------------------------------

                var postojiValidanTest = validniTestovi.Any(x =>
                    x.PREDMET_ID == item.PredmetId &&
                    x.TEST_KLASA_ID == trazenaKlasaId.Value);

                if (!postojiValidanTest)
                {
                    item.RazlogNemoguceDodjele =
                        $"Za predmet '{item.NazivPredmeta}' trenutno " +
                        $"ne postoji aktivan i validan test klase " +
                        $"{item.PreporucenaKlasaTesta}.";

                    model.Predmeti.Add(item);
                    continue;
                }

                // -----------------------------------------------
                // 8.12. SVI USLOVI SU ISPUNJENI
                // -----------------------------------------------

                item.MozeRucnaDodjela = true;
                item.RazlogNemoguceDodjele = null;

                model.Predmeti.Add(item);
            }

            return model;
        }
    }
}
