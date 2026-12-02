
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio_LMS.Models;

namespace SIA.Sapio_LMS.Services
{
    public class UserTrainingMatrixService
    {
        private readonly V3MatrixApiService _v3MatrixApiService;
        private readonly ApplicationDbContext _dbContext;

        public UserTrainingMatrixService(
            V3MatrixApiService v3MatrixApiService,
            ApplicationDbContext dbContext)
        {
            _v3MatrixApiService = v3MatrixApiService;
            _dbContext = dbContext;
        }



        public async Task<UserTrainingMatrixVM?> GetForRadnikAsync(int? accessKey)
        {
            if (!accessKey.HasValue || accessKey.Value <= 0)
                return null;

            var now = DateTime.Now;
            var danas = now.Date;
            var granicaIsteka = danas.AddDays(60);

            // ============================================================
            // 1. DOHVAT V3 MATRICE RADNIKA
            // ============================================================

            var matrixDto = await _v3MatrixApiService
                .GetMatrixByRadnikAsync(accessKey.Value);

            if (matrixDto == null)
                return null;

            var programIds = matrixDto.ProgramIds ?? new List<int>();

            // ============================================================
            // 2. POVEZIVANJE V3 PROGRAMA I LMS PREDMETA
            // ============================================================

            var sviPredmeti = await _dbContext.PREDMETI
                .AsNoTracking()
                .Where(p => p.V3_ID_OBUKE.HasValue)
                .OrderBy(p => p.NAZIV)
                .ToListAsync();

            var predmeti = sviPredmeti
                .Where(p =>
                    p.V3_ID_OBUKE.HasValue &&
                    programIds.Contains(p.V3_ID_OBUKE.Value))
                .Select(p => new UserTrainingMatrixItemVM
                {
                    PredmetId = p.ID,
                    V3IdObuke = p.V3_ID_OBUKE,
                    Oznaka = p.OZNAKA,
                    Naziv = p.NAZIV,
                    NazivEng = p.NAZIV_ENG,
                    Aktivan = p.AKTIVNO
                })
                .ToList();

            // ============================================================
            // 3. LOKALNI LMS KORISNIK
            // ============================================================

            var lokalniKorisnikId = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(k => k.ACCESS_KEY == accessKey.Value)
                .Select(k => (int?)k.ID)
                .FirstOrDefaultAsync();

            // ============================================================
            // 4. KLASE TESTOVA
            // ============================================================

            var klaseTestova = await _dbContext.TEST_KLASE
                .AsNoTracking()
                .Where(x =>
                    x.AKTIVNO == "Y" &&
                    (x.SIFRA == "STICANJE" || x.SIFRA == "OBNOVA"))
                .Select(x => new
                {
                    x.ID,
                    x.SIFRA
                })
                .ToListAsync();

            var klasaSticanjeId = klaseTestova
                .Where(x => x.SIFRA == "STICANJE")
                .Select(x => (int?)x.ID)
                .FirstOrDefault();

            var klasaObnovaId = klaseTestova
                .Where(x => x.SIFRA == "OBNOVA")
                .Select(x => (int?)x.ID)
                .FirstOrDefault();

            // ============================================================
            // 5. OBRADA SVIH PREDMETA IZ V3 MATRICE
            // ============================================================

            foreach (var predmet in predmeti)
            {
                // Početne vrijednosti za ručnu dodjelu

                predmet.PrikaziDugmeDodjele = false;
                predmet.MozeRucnaDodjela = false;
                predmet.PreporucenaKlasaTesta = null;
                predmet.RazlogNemoguceDodjele = null;
                predmet.PotrebnaIntervencijaAdmina = false;

                // --------------------------------------------------------
                // 5.1. V3 STATUS OBUKE
                // --------------------------------------------------------

                if (predmet.V3IdObuke.HasValue)
                {
                    var v3Response = await _v3MatrixApiService
                        .GetRadniciProgramStatusAsync(
                            predmet.V3IdObuke.Value);

                    var v3Radnik = v3Response?.Users?
                        .FirstOrDefault(x =>
                            x.RadnikId == matrixDto.RadnikId);

                    if (v3Radnik == null)
                    {
                        predmet.V3Status = "Nepoznato";
                    }
                    else
                    {
                        predmet.V3ImaDozvolu = v3Radnik.ImaDozvolu;
                        predmet.V3Isteklo = v3Radnik.Isteklo;

                        predmet.V3DatumVaziDo = v3Radnik.DatumVaziDo;

                        predmet.V3DanaDoIsteka =
                            v3Radnik.DatumVaziDo.HasValue
                                ? (v3Radnik.DatumVaziDo.Value.Date - danas).Days
                                : v3Radnik.DanaDoIsteka;

                        if (v3Radnik.Isteklo ||
                            (v3Radnik.DatumVaziDo.HasValue &&
                             v3Radnik.DatumVaziDo.Value.Date < danas))
                        {
                            predmet.V3Status = "Obuka istekla";
                        }
                        else if (!v3Radnik.ImaDozvolu)
                        {
                            predmet.V3Status = "Nema evidencije";
                        }
                        else if (!v3Radnik.DatumVaziDo.HasValue)
                        {
                            predmet.V3Status = "Nepoznato";
                        }
                        else if (v3Radnik.DatumVaziDo.Value.Date <= granicaIsteka)
                        {
                            predmet.V3Status = "Uskoro ističe";
                        }
                        else
                        {
                            predmet.V3Status = "Važeća obuka";
                        }
                    }
                }

                // --------------------------------------------------------
                // 5.2. ODREĐIVANJE KLASE TESTA PREMA V3
                // --------------------------------------------------------
                //
                // NEMA EVIDENCIJE  -> STICANJE
                // OBUKA ISTEKLA   -> STICANJE
                // ISTIČE <= 60    -> OBNOVA
                // VAŽI > 60       -> NEMA DODJELE
                //
                // Ne koristimo TRAJANJE_OBUKE iz LMS baze.
                // Za V3 matricu mjerodavni su podaci iz V3 API-ja.
                // --------------------------------------------------------

                if (predmet.V3Status == "Nema evidencije" ||
                    predmet.V3Status == "Obuka istekla")
                {
                    predmet.PreporucenaKlasaTesta = "STICANJE";
                }
                else if (predmet.V3Status == "Uskoro ističe" &&
                         predmet.V3DanaDoIsteka.HasValue &&
                         predmet.V3DanaDoIsteka.Value >= 0 &&
                         predmet.V3DanaDoIsteka.Value <= 60)
                {
                    predmet.PreporucenaKlasaTesta = "OBNOVA";
                }
                else
                {
                    predmet.RazlogNemoguceDodjele =
                        "Obuka trenutno ne zahtijeva novu dodjelu.";
                }

                // --------------------------------------------------------
                // 5.3. LMS STATUS TESTIRANJA
                // --------------------------------------------------------

                if (!lokalniKorisnikId.HasValue)
                {
                    predmet.LmsStatus = "Korisnik nije povezan s LMS-om";

                    predmet.RazlogNemoguceDodjele =
                        "Nije pronađen povezani LMS korisnik.";

                    continue;
                }

                // Sve prethodne dodjele korisnika za ovaj predmet.
                // Uključujemo sve testove istog predmeta.

                var sveDodjele = await _dbContext.DODIJELJENI_TESTOVI
                    .AsNoTracking()
                    .Where(x =>
                        x.KORISNIK_ID == lokalniKorisnikId.Value &&
                        x.TEST.PREDMET_ID == predmet.PredmetId)
                    .OrderByDescending(x => x.DATUM_DODJELE)
                    .ThenByDescending(x => x.ID)
                    .Select(x => new
                    {
                        x.ID,
                        x.TEST_ID,
                        x.DATUM_DODJELE,
                        x.ROK_ZA_POLAGANJE,
                        x.AKTIVNO,
                        x.STATUS
                    })
                    .ToListAsync();

                var posljednjaDodjela = sveDodjele.FirstOrDefault();

                if (posljednjaDodjela == null)
                {
                    predmet.LmsStatus = "Nema dodijeljenog testa";
                }
                else
                {
                    predmet.LmsDodjelaId = posljednjaDodjela.ID;
                    predmet.LmsTestId = posljednjaDodjela.TEST_ID;

                    predmet.LmsDatumDodjele =
                        posljednjaDodjela.DATUM_DODJELE;

                    predmet.LmsRokZaPolaganje =
                        posljednjaDodjela.ROK_ZA_POLAGANJE;

                    // Pokušaje povezujemo direktno preko ID-a dodjele.

                    var pokusaji = await _dbContext.POLAGANJE_TESTA
                        .AsNoTracking()
                        .Where(x =>
                            x.DODIJELJENI_TEST_ID == posljednjaDodjela.ID)
                        .OrderByDescending(x => x.DATUM_POCETKA)
                        .ThenByDescending(x => x.ID)
                        .ToListAsync();

                    predmet.LmsBrojPokusaja = pokusaji
                        .Count(x => x.STATUS != "CANCELLED");

                    predmet.LmsNajboljiProcenat = pokusaji
                        .Where(x =>
                            x.STATUS != "CANCELLED" &&
                            x.PROCENAT.HasValue)
                        .Select(x => x.PROCENAT)
                        .DefaultIfEmpty()
                        .Max();

                    if (posljednjaDodjela.AKTIVNO != "Y")
                    {
                        predmet.LmsStatus = "Neaktivna dodjela";
                    }
                    else if (pokusaji.Any(x => x.IS_PASSED == "Y"))
                    {
                        predmet.LmsStatus = "Položen u LMS-u";
                    }
                    else if (pokusaji.Any(x =>
                                 x.STATUS == "IN_PROGRESS" &&
                                 x.VRIJEME_ISTEKA >= now))
                    {
                        predmet.LmsStatus = "Polaganje u toku";
                    }
                    else if (pokusaji.Any(x =>
                                 x.STATUS == "PENDING_REVIEW"))
                    {
                        predmet.LmsStatus = "Na ocjenjivanju";
                    }
                    else if (
                        posljednjaDodjela.ROK_ZA_POLAGANJE.HasValue &&
                        posljednjaDodjela.ROK_ZA_POLAGANJE.Value < now)
                    {
                        predmet.LmsStatus = "Rok testa istekao";
                    }
                    else if (pokusaji.Any(x => x.IS_PASSED == "N"))
                    {
                        predmet.LmsStatus = "Nije položen u LMS-u";
                    }
                    else
                    {
                        predmet.LmsStatus = "Test dodijeljen";
                    }
                }

                // ========================================================
                // 6. PROVJERA MOGUĆNOSTI RUČNE DODJELE
                // ========================================================

                // 6.1. Da li V3 uopće zahtijeva novu obuku?

                if (string.IsNullOrWhiteSpace(
                        predmet.PreporucenaKlasaTesta))
                {
                    // Obuka važi više od 60 dana
                    // ili V3 status nije pouzdano utvrđen.
                    // Dugme se ne prikazuje.

                    continue;
                }

                // 6.2. Predmet mora biti aktivan.

                if (predmet.Aktivan != "Y")
                {
                    predmet.RazlogNemoguceDodjele =
                        "Predmet nije aktivan.";

                    continue;
                }

                // --------------------------------------------------------
                // 6.2a. POLOŽENO U LMS-u, A V3 JOŠ NIJE AŽURIRAN
                // --------------------------------------------------------
                //
                // Novi datum važenja u V3 admin upisuje ručno.
                // Dok to ne uradi, V3 i dalje prikazuje stari
                // (ili nikakav) datum, pa bi sistem ponudio novu
                // dodjelu iako je korisnik već položio.
                //
                // Položeno u trenutnom ciklusu = uspješno LMS
                // polaganje od (V3 datum isteka - 60 dana).
                // Ako V3 nema datum, gledamo bilo koje
                // uspješno polaganje predmeta.
                // --------------------------------------------------------

                var pocetakCiklusa = predmet.V3DatumVaziDo.HasValue
                    ? predmet.V3DatumVaziDo.Value.Date.AddDays(-60)
                    : DateTime.MinValue;

                var polozenoUCiklusu = await _dbContext.POLAGANJE_TESTA
                    .AsNoTracking()
                    .Where(x =>
                        x.KORISNIK_ID == lokalniKorisnikId.Value &&
                        x.Test.PREDMET_ID == predmet.PredmetId &&
                        x.IS_PASSED == "Y" &&
                        x.STATUS != "CANCELLED" &&
                        x.DATUM_ZAVRSETKA.HasValue &&
                        x.DATUM_ZAVRSETKA.Value >= pocetakCiklusa)
                    .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                    .Select(x => x.DATUM_ZAVRSETKA)
                    .FirstOrDefaultAsync();

                if (polozenoUCiklusu.HasValue)
                {
                    predmet.RazlogNemoguceDodjele =
                        "Korisnik je položio test u LMS-u " +
                        polozenoUCiklusu.Value.ToString("dd.MM.yyyy") +
                        ". Potrebno je upisati novi datum važenja u V3.";

                    continue;
                }

                // --------------------------------------------------------
                // 6.3. PROVJERA VAŽEĆIH DODJELA
                // --------------------------------------------------------
                //
                // Ako postoji aktivna dodjela čiji rok još traje,
                // ne prikazujemo dugme.
                //
                // Provjera je na nivou PREDMETA, ne TEST_ID-a.
                //
                // Ako je rok istekao, prethodna dodjela više
                // ne blokira ručnu administratorsku intervenciju.
                // --------------------------------------------------------

                var imaVazecuDodjelu = sveDodjele.Any(x =>
                    x.AKTIVNO == "Y" &&
                    (
                        !x.ROK_ZA_POLAGANJE.HasValue ||
                        x.ROK_ZA_POLAGANJE.Value >= now
                    ));

                if (imaVazecuDodjelu)
                {
                    predmet.RazlogNemoguceDodjele =
                        "Korisnik već ima dodijeljen test za ovaj predmet " +
                        "i rok za polaganje još traje.";

                    continue;
                }

                // --------------------------------------------------------
                // 6.4. PROVJERA NERIJEŠENIH POLAGANJA
                // --------------------------------------------------------
                //
                // Ne dozvoljavamo dodjelu dok postoji aktivno
                // polaganje ili polaganje koje čeka ocjenjivanje.
                // --------------------------------------------------------

                var imaNerijesenoPolaganje =
                    await _dbContext.POLAGANJE_TESTA
                        .AsNoTracking()
                        .AnyAsync(x =>
                            x.KORISNIK_ID == lokalniKorisnikId.Value &&
                            x.Test.PREDMET_ID == predmet.PredmetId &&
                            (
                                (
                                    x.STATUS == "IN_PROGRESS" &&
                                    x.VRIJEME_ISTEKA >= now
                                ) ||
                                x.STATUS == "PENDING_REVIEW"
                            ));

                if (imaNerijesenoPolaganje)
                {
                    predmet.RazlogNemoguceDodjele =
                        "Korisnik ima polaganje u toku ili pokušaj " +
                        "koji čeka ocjenjivanje.";

                    continue;
                }

                // --------------------------------------------------------
                // 6.5. PRIKAZ DUGMETA
                // --------------------------------------------------------
                //
                // Došli smo ovdje jer:
                // - V3 obuka zahtijeva polaganje
                // - nema važeće dodjele
                // - nema neriješenog polaganja
                //
                // Dugme prikazujemo čak i ako trenutno ne postoji
                // odgovarajući aktivan test.
                // --------------------------------------------------------

                predmet.PrikaziDugmeDodjele = true;

                // Ako postoji prethodna istekla dodjela,
                // označavamo da je potrebna intervencija admina.

                var postojiIsteklaDodjela = sveDodjele.Any(x =>
                    x.AKTIVNO == "Y" &&
                    x.ROK_ZA_POLAGANJE.HasValue &&
                    x.ROK_ZA_POLAGANJE.Value < now);

                predmet.PotrebnaIntervencijaAdmina =
                    postojiIsteklaDodjela;

                // --------------------------------------------------------
                // 6.6. ODREĐIVANJE ID-a KLASE TESTA
                // --------------------------------------------------------

                int? trazenaKlasaId =
                    predmet.PreporucenaKlasaTesta == "STICANJE"
                        ? klasaSticanjeId
                        : klasaObnovaId;

                if (!trazenaKlasaId.HasValue)
                {
                    predmet.RazlogNemoguceDodjele =
                        "Klasa testa " +
                        predmet.PreporucenaKlasaTesta +
                        " nije pronađena ili nije aktivna.";

                    continue;
                }

                // --------------------------------------------------------
                // 6.7. PROVJERA VALIDNOG TESTA
                // --------------------------------------------------------
                //
                // Test mora:
                // - pripadati predmetu
                // - pripadati traženoj klasi
                // - biti aktivan
                // - imati STATUS = ACTIVE
                // - biti u važećem periodu DATUM_OD / DATUM_DO
                // --------------------------------------------------------

                var postojiValidanTest = await _dbContext.TESTOVI
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.PREDMET_ID == predmet.PredmetId &&
                        x.TEST_KLASA_ID == trazenaKlasaId.Value &&
                        x.AKTIVNO == "Y" &&
                        x.STATUS == "ACTIVE" &&
                        x.DATUM_OD <= now &&
                        x.DATUM_DO >= now);

                if (!postojiValidanTest)
                {
                    predmet.RazlogNemoguceDodjele =
                        "Za predmet '" + predmet.Naziv +
                        "' trenutno ne postoji aktivan i validan " +
                        "test klase " +
                        predmet.PreporucenaKlasaTesta + ".";

                    // Dugme je vidljivo, ali dodjela nije moguća.
                    predmet.MozeRucnaDodjela = false;

                    continue;
                }

                // --------------------------------------------------------
                // 6.8. SVI USLOVI SU ISPUNJENI
                // --------------------------------------------------------

                predmet.MozeRucnaDodjela = true;
                predmet.RazlogNemoguceDodjele = null;
            }

            // ============================================================
            // 7. VRAĆANJE VIEWMODELA
            // ============================================================

            return new UserTrainingMatrixVM
            {
                RadnikId = matrixDto.RadnikId,
                IdZanimanja = matrixDto.IdZanimanja,
                NazivRadnogMjesta = matrixDto.NazivRadnogMjesta,
                Predmeti = predmeti
            };
        }


    }
}
