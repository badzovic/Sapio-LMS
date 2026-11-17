
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio_LMS.Areas.Admin.Models;
using SIA.Sapio_LMS.Services;

namespace SIA.Sapio_LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ExpiringTrainingsController : BaseAdminController
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly V3MatrixApiService _v3MatrixApiService;
        private readonly ILogger<ExpiringTrainingsController> _logger;
        private readonly IWebHostEnvironment _environment;

        public ExpiringTrainingsController(
            ApplicationDbContext dbContext,
            V3MatrixApiService v3MatrixApiService,
            ILogger<ExpiringTrainingsController> logger,
            IWebHostEnvironment environment)
        {
            _dbContext = dbContext;
            _v3MatrixApiService = v3MatrixApiService;
            _logger = logger;
            _environment = environment;
        }

        // =====================================================
        // INDEX - TRI MATRICE
        // =====================================================

        //[HttpGet]
        //public async Task<IActionResult> Index(
        //    string tab = "v3",
        //    string? search = null)
        //{
        //    tab = (tab ?? "v3").Trim().ToLowerInvariant();

        //    if (tab != "v3" &&
        //        tab != "custom" &&
        //        tab != "ostala")
        //    {
        //        tab = "v3";
        //    }

        //    var model = new ExpiringTrainingsIndexVM
        //    {
        //        AktivniTab = tab,
        //        Search = search
        //    };

        //    // =================================================
        //    // 1. V3 MATRICA
        //    // =================================================

        //    if (tab == "v3")
        //    {
        //        try
        //        {
        //            model.V3Korisnici =
        //                await GetV3SporneKorisnikeAsync();

        //            if (!string.IsNullOrWhiteSpace(search))
        //            {
        //                var pojam = search.Trim();

        //                model.V3Korisnici = model.V3Korisnici
        //                    .Where(x =>
        //                        x.Ime.Contains(
        //                            pojam,
        //                            StringComparison.OrdinalIgnoreCase) ||
        //                        x.Prezime.Contains(
        //                            pojam,
        //                            StringComparison.OrdinalIgnoreCase) ||
        //                        x.ImePrezime.Contains(
        //                            pojam,
        //                            StringComparison.OrdinalIgnoreCase))
        //                    .ToList();
        //            }
        //        }
        //        catch (Exception ex)
        //        {
        //            _logger.LogError(
        //                ex,
        //                "Greška pri učitavanju V3 pregleda spornih obuka.");

        //            model.V3Greska =
        //                "V3 podaci trenutno nisu mogli biti potpuno učitani. " +
        //                "Pokušajte ponovo ili provjerite dostupnost V3 API-ja.";

        //            model.V3Korisnici.Clear();
        //        }
        //    }

        //    // =================================================
        //    // 2. CUSTOM MATRICA
        //    // =================================================

        //    else if (tab == "custom")
        //    {
        //        try
        //        {
        //            model.CustomKorisnici =
        //                await GetCustomSporneKorisnikeAsync();

        //            if (!string.IsNullOrWhiteSpace(search))
        //            {
        //                var pojam = search.Trim();

        //                model.CustomKorisnici = model.CustomKorisnici
        //                    .Where(x =>
        //                        x.Ime.Contains(
        //                            pojam,
        //                            StringComparison.OrdinalIgnoreCase) ||
        //                        x.Prezime.Contains(
        //                            pojam,
        //                            StringComparison.OrdinalIgnoreCase) ||
        //                        x.ImePrezime.Contains(
        //                            pojam,
        //                            StringComparison.OrdinalIgnoreCase))
        //                    .ToList();
        //            }
        //        }
        //        catch (Exception ex)
        //        {
        //            _logger.LogError(
        //                ex,
        //                "Greška pri učitavanju Custom matrice spornih obuka.");

        //            // U Development okruženju prikazujemo
        //            // stvarni razlog radi dijagnostike.
        //            //
        //            // U produkciji ne otkrivamo SQL/API detalje.

        //            model.CustomGreska = _environment.IsDevelopment()
        //                ? ex.Message
        //                : "Podaci Custom matrice trenutno nisu mogli " +
        //                  "biti potpuno učitani. Pokušajte ponovo.";

        //            model.CustomKorisnici.Clear();
        //        }
        //    }


        //    else if (tab == "ostala")
        //    {
        //        try
        //        {
        //            model.OstalaPolaganjaKorisnici =
        //                await GetOstalaSpornaPolaganjaAsync();

        //            if (!string.IsNullOrWhiteSpace(search))
        //            {
        //                var pojam = search.Trim();

        //                model.OstalaPolaganjaKorisnici =
        //                    model.OstalaPolaganjaKorisnici
        //                        .Where(x =>
        //                            x.Ime.Contains(
        //                                pojam,
        //                                StringComparison.OrdinalIgnoreCase) ||
        //                            x.Prezime.Contains(
        //                                pojam,
        //                                StringComparison.OrdinalIgnoreCase) ||
        //                            x.ImePrezime.Contains(
        //                                pojam,
        //                                StringComparison.OrdinalIgnoreCase))
        //                        .ToList();
        //            }
        //        }
        //        catch (Exception ex)
        //        {
        //            _logger.LogError(
        //                ex,
        //                "Greška pri učitavanju pregleda Ostalih polaganja.");

        //            model.OstalaGreska = _environment.IsDevelopment()
        //                ? ex.Message
        //                : "Podaci Ostalih polaganja trenutno nisu mogli " +
        //                  "biti potpuno učitani. Pokušajte ponovo.";

        //            model.OstalaPolaganjaKorisnici.Clear();
        //        }
        //    }


        //    // =================================================
        //    // 3. OSTALA POLAGANJA
        //    // =================================================
        //    //
        //    // Povezujemo u narednom koraku.
        //    // =================================================

        //    return View(model);
        //}

        // =====================================================
        // INDEX - TRI MATRICE
        // =====================================================


        // =====================================================
        // INDEX - TRI MATRICE
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            string tab = "v3",
            string? search = null)
        {
            tab = (tab ?? "v3").Trim().ToLowerInvariant();

            if (tab != "v3" &&
                tab != "custom" &&
                tab != "ostala")
            {
                tab = "v3";
            }

            var model = new ExpiringTrainingsIndexVM
            {
                AktivniTab = tab,
                Search = search
            };

            // =================================================
            // 1. V3 MATRICA
            // =================================================

            if (tab == "v3")
            {
                try
                {
                    model.V3Korisnici =
                        await GetV3SporneKorisnikeAsync();

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        var pojam = search.Trim();

                        model.V3Korisnici = model.V3Korisnici
                            .Where(x =>
                                x.Ime.Contains(
                                    pojam,
                                    StringComparison.OrdinalIgnoreCase) ||
                                x.Prezime.Contains(
                                    pojam,
                                    StringComparison.OrdinalIgnoreCase) ||
                                x.ImePrezime.Contains(
                                    pojam,
                                    StringComparison.OrdinalIgnoreCase))
                            .ToList();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Greška pri učitavanju V3 pregleda spornih obuka.");

                    model.V3Greska =
                        "V3 podaci trenutno nisu mogli biti potpuno učitani. " +
                        "Pokušajte ponovo ili provjerite dostupnost V3 API-ja.";

                    model.V3Korisnici.Clear();
                }
            }

            // =================================================
            // 2. CUSTOM MATRICA
            // =================================================

            else if (tab == "custom")
            {
                try
                {
                    model.CustomKorisnici =
                        await GetCustomSporneKorisnikeAsync();

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        var pojam = search.Trim();

                        model.CustomKorisnici = model.CustomKorisnici
                            .Where(x =>
                                x.Ime.Contains(
                                    pojam,
                                    StringComparison.OrdinalIgnoreCase) ||
                                x.Prezime.Contains(
                                    pojam,
                                    StringComparison.OrdinalIgnoreCase) ||
                                x.ImePrezime.Contains(
                                    pojam,
                                    StringComparison.OrdinalIgnoreCase))
                            .ToList();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Greška pri učitavanju Custom matrice spornih obuka.");

                    model.CustomGreska = _environment.IsDevelopment()
                        ? ex.Message
                        : "Podaci Custom matrice trenutno nisu mogli " +
                          "biti potpuno učitani. Pokušajte ponovo.";

                    model.CustomKorisnici.Clear();
                }
            }

            // =================================================
            // 3. OSTALA POLAGANJA
            // =================================================

            else if (tab == "ostala")
            {
                try
                {
                    model.OstalaPolaganjaKorisnici =
                        await GetOstalaSpornaPolaganjaAsync();

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        var pojam = search.Trim();

                        model.OstalaPolaganjaKorisnici =
                            model.OstalaPolaganjaKorisnici
                                .Where(x =>
                                    x.Ime.Contains(
                                        pojam,
                                        StringComparison.OrdinalIgnoreCase) ||
                                    x.Prezime.Contains(
                                        pojam,
                                        StringComparison.OrdinalIgnoreCase) ||
                                    x.ImePrezime.Contains(
                                        pojam,
                                        StringComparison.OrdinalIgnoreCase))
                                .ToList();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Greška pri učitavanju pregleda Ostalih polaganja.");

                    model.OstalaGreska = _environment.IsDevelopment()
                        ? ex.Message
                        : "Podaci Ostalih polaganja trenutno nisu mogli " +
                          "biti potpuno učitani. Pokušajte ponovo.";

                    model.OstalaPolaganjaKorisnici.Clear();
                }
            }

            // =================================================
            // 4. SORTIRANJE PO UKUPNOM BROJU SPORNIH PREDMETA
            // =================================================
            //
            // Ukupno spornih:
            // - Istekle obuke
            // - Obuke bez evidencije
            // - Obuke koje uskoro isticu
            //
            // Najveci broj spornih predmeta ide prvi.
            // Kod jednakog broja sortiramo po prezimenu i imenu.
            // =================================================

            if (tab == "v3")
            {
                model.V3Korisnici = model.V3Korisnici
                    .OrderByDescending(x =>
                        x.BrojIsteklih +
                        x.BrojBezEvidencije +
                        x.BrojUskoroIstice)
                    .ThenBy(x => x.Prezime)
                    .ThenBy(x => x.Ime)
                    .ToList();
            }
            else if (tab == "custom")
            {
                model.CustomKorisnici = model.CustomKorisnici
                    .OrderByDescending(x =>
                        x.BrojIsteklih +
                        x.BrojBezEvidencije +
                        x.BrojUskoroIstice)
                    .ThenBy(x => x.Prezime)
                    .ThenBy(x => x.Ime)
                    .ToList();
            }
            else if (tab == "ostala")
            {
                model.OstalaPolaganjaKorisnici =
                    model.OstalaPolaganjaKorisnici
                        .OrderByDescending(x =>
                            x.BrojIsteklih +
                            x.BrojBezEvidencije +
                            x.BrojUskoroIstice)
                        .ThenBy(x => x.Prezime)
                        .ThenBy(x => x.Ime)
                        .ToList();
            }

            return View(model);
        }



        private async Task<List<ExpiringTrainingUserVM>>
            GetOstalaSpornaPolaganjaAsync()
        {
            var danas = DateTime.Today;
            var granicaIsteka = danas.AddDays(60);

            var korak = "Učitavanje aktivne matrice Ostalih obuka";

            try
            {
                // =====================================================
                // 1. AKTIVNA OSTALA OBUKA PO KORISNIKU I PREDMETU
                // =====================================================

                var ostaliZapisi = await _dbContext.OSTALE_OBUKE_MATRICA
                    .AsNoTracking()
                    .Where(x => x.AKTIVNO == "Y")
                    .Select(x => new
                    {
                        x.KORISNIK_ID,
                        x.PREDMET_ID
                    })
                    .Distinct()
                    .ToListAsync();

                if (ostaliZapisi.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // =====================================================
                // 2. AKTIVNI LMS KORISNICI
                // =====================================================
                //
                // SQL EXISTS umjesto Contains nad lokalnom listom.
                // =====================================================

                korak = "Učitavanje aktivnih LMS korisnika";

                var korisnici = await _dbContext.KORISNICI
                    .AsNoTracking()
                    .Where(x =>
                        x.AKTIVAN == "Y" &&
                        _dbContext.OSTALE_OBUKE_MATRICA.Any(o =>
                            o.KORISNIK_ID == x.ID &&
                            o.AKTIVNO == "Y"))
                    .Select(x => new
                    {
                        x.ID,
                        x.USER_ID,
                        x.IME,
                        x.PREZIME,
                        x.TIP_KORISNIKA_ID,
                        x.ACCESS_KEY
                    })
                    .ToListAsync();

                var korisniciById = korisnici
                    .ToDictionary(x => x.ID);

                if (korisniciById.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // =====================================================
                // 3. PREDMETI AKTIVNE CUSTOM MATRICE
                // =====================================================
                //
                // Ako je predmet aktivan u Custom matrici,
                // ne prikazujemo ga i u Ostalim polaganjima.
                // =====================================================

                korak = "Učitavanje Custom predmeta za izuzimanje";

                var customPredmeti = await _dbContext.KORISNIK_PREDMETI
                    .AsNoTracking()
                    .Where(x =>
                        x.AKTIVNO == "Y" &&
                        _dbContext.OSTALE_OBUKE_MATRICA.Any(o =>
                            o.KORISNIK_ID == x.KORISNIK_ID &&
                            o.PREDMET_ID == x.PREDMET_ID &&
                            o.AKTIVNO == "Y"))
                    .Select(x => new
                    {
                        x.KORISNIK_ID,
                        x.PREDMET_ID
                    })
                    .Distinct()
                    .ToListAsync();

                var customSet = customPredmeti
                    .Select(x => (
                        x.KORISNIK_ID,
                        x.PREDMET_ID
                    ))
                    .ToHashSet();

                // =====================================================
                // 4. PREDMETI KOJI IMAJU DODJELU TESTA
                // =====================================================
                //
                // UserOtherTrainingsService prikazuje samo
                // aktivne Ostale predmete sa dodjelom.
                //
                // Isti uslov primjenjujemo ovdje.
                // =====================================================

                korak = "Učitavanje dodjela Ostalih polaganja";

                var dodijeljeniPredmeti =
                    await _dbContext.DODIJELJENI_TESTOVI
                        .AsNoTracking()
                        .Where(x =>
                            _dbContext.OSTALE_OBUKE_MATRICA.Any(o =>
                                o.KORISNIK_ID == x.KORISNIK_ID &&
                                o.PREDMET_ID == x.TEST.PREDMET_ID &&
                                o.AKTIVNO == "Y"))
                        .Select(x => new
                        {
                            x.KORISNIK_ID,
                            PredmetId = x.TEST.PREDMET_ID
                        })
                        .Distinct()
                        .ToListAsync();

                var dodijeljeniSet = dodijeljeniPredmeti
                    .Select(x => (
                        x.KORISNIK_ID,
                        x.PredmetId
                    ))
                    .ToHashSet();

                // =====================================================
                // 5. PRIPREMA PREDMETA ZA OBRADU
                // =====================================================

                var predmetiZaObradu = ostaliZapisi
                    .Where(x =>
                        korisniciById.ContainsKey(x.KORISNIK_ID) &&
                        dodijeljeniSet.Contains((
                            x.KORISNIK_ID,
                            x.PREDMET_ID
                        )) &&
                        !customSet.Contains((
                            x.KORISNIK_ID,
                            x.PREDMET_ID
                        )))
                    .ToList();

                if (predmetiZaObradu.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // =====================================================
                // 6. PODACI O PREDMETIMA
                // =====================================================

                korak = "Učitavanje podataka o predmetima";

                var predmetiInfo = await _dbContext.PREDMETI
                    .AsNoTracking()
                    .Where(p =>
                        _dbContext.OSTALE_OBUKE_MATRICA.Any(o =>
                            o.PREDMET_ID == p.ID &&
                            o.AKTIVNO == "Y"))
                    .Select(p => new
                    {
                        p.ID,
                        p.V3_ID_OBUKE,
                        p.TRAJANJE_OBUKE_ID
                    })
                    .ToListAsync();

                var predmetiById = predmetiInfo
                    .ToDictionary(x => x.ID);

                // =====================================================
                // 7. TRAJANJE OBUKE
                // =====================================================

                korak = "Učitavanje šifrarnika trajanja obuke";

                var trajanjaObuka = await _dbContext.TRAJANJE_OBUKE
                    .AsNoTracking()
                    .ToDictionaryAsync(
                        x => x.ID,
                        x => x.VRIJEDNOST_MJ);

                // =====================================================
                // 8. SVA USPJEŠNA LMS POLAGANJA
                // =====================================================
                //
                // Gledamo historiju na nivou korisnika i predmeta.
                // Ne ograničavamo se na posljednju dodjelu.
                //
                // CANCELLED pokušaje ne računamo.
                // =====================================================

                korak = "Učitavanje uspješnih LMS polaganja";

                var uspjesnaPolaganja =
                    await _dbContext.POLAGANJE_TESTA
                        .AsNoTracking()
                        .Where(x =>
                            x.IS_PASSED == "Y" &&
                            x.STATUS != "CANCELLED" &&
                            _dbContext.OSTALE_OBUKE_MATRICA.Any(o =>
                                o.KORISNIK_ID == x.KORISNIK_ID &&
                                o.PREDMET_ID == x.Test.PREDMET_ID &&
                                o.AKTIVNO == "Y"))
                        .Select(x => new
                        {
                            x.ID,
                            x.KORISNIK_ID,
                            PredmetId = x.Test.PREDMET_ID,
                            x.DATUM_ZAVRSETKA
                        })
                        .ToListAsync();

                // Zadnje uspješno završeno polaganje.
                //
                // Ako postoji položen test bez datuma
                // i nijedan položen sa datumom, na profilu
                // stoji "Nepotpuna LMS evidencija".

                var posljednjaUspjesnaPoPredmetu = uspjesnaPolaganja
                    .GroupBy(x => (
                        x.KORISNIK_ID,
                        x.PredmetId
                    ))
                    .ToDictionary(
                        g => g.Key,
                        g => g
                            .Where(x => x.DATUM_ZAVRSETKA.HasValue)
                            .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                            .ThenByDescending(x => x.ID)
                            .Select(x => x.DATUM_ZAVRSETKA)
                            .FirstOrDefault()
                    );

                // =====================================================
                // 9. RAČUNANJE STATUSA OSTALIH OBUKA
                // =====================================================

                korak = "Računanje statusa Ostalih polaganja";

                var kandidati = new List<(
                    int KorisnikId,
                    int PredmetId,
                    int? V3ProgramId,
                    string Status
                )>();

                foreach (var zapis in predmetiZaObradu)
                {
                    if (!predmetiById.TryGetValue(
                            zapis.PREDMET_ID,
                            out var predmet))
                    {
                        continue;
                    }

                    // ---------------------------------------------
                    // 9.1. POSLJEDNJE USPJEŠNO POLAGANJE
                    // ---------------------------------------------

                    var imaPolozenTest =
                        posljednjaUspjesnaPoPredmetu.TryGetValue(
                            (
                                zapis.KORISNIK_ID,
                                zapis.PREDMET_ID
                            ),
                            out var datumPosljednjeg);

                    // ---------------------------------------------
                    // 9.2. NEMA POLOŽENE OBUKE
                    // ---------------------------------------------

                    if (!imaPolozenTest)
                    {
                        kandidati.Add((
                            zapis.KORISNIK_ID,
                            zapis.PREDMET_ID,
                            predmet.V3_ID_OBUKE,
                            "NEMA_POLOZENE"
                        ));

                        continue;
                    }

                    // ---------------------------------------------
                    // 9.3. NEPOTPUNA LMS EVIDENCIJA
                    // ---------------------------------------------
                    //
                    // Postoji položen rezultat, ali nema datuma
                    // završetka nijednog uspješnog pokušaja.
                    //
                    // Takvu obuku ne proglašavamo isteklom.
                    // ---------------------------------------------

                    if (!datumPosljednjeg.HasValue)
                    {
                        continue;
                    }

                    // ---------------------------------------------
                    // 9.4. TRAJANJE OBUKE
                    // ---------------------------------------------

                    if (!predmet.TRAJANJE_OBUKE_ID.HasValue ||
                        !trajanjaObuka.TryGetValue(
                            predmet.TRAJANJE_OBUKE_ID.Value,
                            out var mjeseci) ||
                        mjeseci < 0)
                    {
                        // Trajanje nije definisano.
                        continue;
                    }

                    // Nula mjeseci = neograničeno važenje.

                    if (mjeseci == 0)
                    {
                        continue;
                    }

                    // ---------------------------------------------
                    // 9.5. DATUM VAŽENJA
                    // ---------------------------------------------

                    var datumVaziDo = datumPosljednjeg.Value
                        .Date
                        .AddMonths(mjeseci);

                    if (datumVaziDo < danas)
                    {
                        kandidati.Add((
                            zapis.KORISNIK_ID,
                            zapis.PREDMET_ID,
                            predmet.V3_ID_OBUKE,
                            "ISTEKLO"
                        ));
                    }
                    else if (datumVaziDo <= granicaIsteka)
                    {
                        kandidati.Add((
                            zapis.KORISNIK_ID,
                            zapis.PREDMET_ID,
                            predmet.V3_ID_OBUKE,
                            "USKORO"
                        ));
                    }
                }

                if (kandidati.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // =====================================================
                // 10. IZUZIMANJE PREDMETA IZ V3 MATRICE
                // =====================================================
                //
                // V3 služi samo da ustanovimo pripada li
                // predmet korisnikovoj primarnoj matrici.
                //
                // Ne koristimo V3 datum važenja.
                // =====================================================

                korak = "Provjera pripadnosti V3 matrici";

                var kandidatKorisnikIds = kandidati
                    .Where(x => x.V3ProgramId.HasValue)
                    .Select(x => x.KorisnikId)
                    .ToHashSet();

                var interniZaProvjeru = korisnici
                    .Where(x =>
                        kandidatKorisnikIds.Contains(x.ID) &&
                        x.TIP_KORISNIKA_ID == 1 &&
                        x.ACCESS_KEY.HasValue &&
                        x.ACCESS_KEY.Value > 0)
                    .ToList();

                var v3ProgramiPoKorisniku =
                    new Dictionary<int, HashSet<int>>();

                using (var ogranicenje = new SemaphoreSlim(6))
                {
                    var zadaci = interniZaProvjeru
                        .Select(async korisnik =>
                        {
                            await ogranicenje.WaitAsync();

                            try
                            {
                                var matrica =
                                    await _v3MatrixApiService
                                        .GetMatrixByRadnikAsync(
                                            korisnik.ACCESS_KEY!.Value);

                                var programi = (matrica?.ProgramIds
                                    ?? new List<int>())
                                    .ToHashSet();

                                return (
                                    KorisnikId: korisnik.ID,
                                    Programi: programi
                                );
                            }
                            finally
                            {
                                ogranicenje.Release();
                            }
                        })
                        .ToList();

                    var rezultati = await Task.WhenAll(zadaci);

                    foreach (var rezultat in rezultati)
                    {
                        v3ProgramiPoKorisniku[rezultat.KorisnikId] =
                            rezultat.Programi;
                    }
                }

                // =====================================================
                // 11. GRUPISANJE PO KORISNIKU
                // =====================================================
                //
                // Svaki korisnik se pojavljuje jednom,
                // čak i kada ima više spornih predmeta.
                // =====================================================

                korak = "Grupisanje spornih korisnika";

                var rezultatPoKorisniku =
                    new Dictionary<int, ExpiringTrainingUserVM>();

                foreach (var kandidat in kandidati)
                {
                    if (!korisniciById.TryGetValue(
                            kandidat.KorisnikId,
                            out var korisnik))
                    {
                        continue;
                    }

                    // Predmet je dio korisnikove V3 matrice.
                    // Ne prikazujemo ga u Ostalim polaganjima.

                    if (kandidat.V3ProgramId.HasValue &&
                        v3ProgramiPoKorisniku.TryGetValue(
                            kandidat.KorisnikId,
                            out var v3Programi) &&
                        v3Programi.Contains(
                            kandidat.V3ProgramId.Value))
                    {
                        continue;
                    }

                    if (!rezultatPoKorisniku.TryGetValue(
                            kandidat.KorisnikId,
                            out var stavka))
                    {
                        stavka = new ExpiringTrainingUserVM
                        {
                            KorisnikId = korisnik.ID,
                            UserId = korisnik.USER_ID,
                            Ime = korisnik.IME ?? "",
                            Prezime = korisnik.PREZIME ?? ""
                        };

                        rezultatPoKorisniku.Add(
                            kandidat.KorisnikId,
                            stavka);
                    }

                    // ---------------------------------------------
                    // BROJAČI
                    // ---------------------------------------------

                    switch (kandidat.Status)
                    {
                        case "ISTEKLO":
                            stavka.BrojIsteklih++;
                            break;

                        case "USKORO":
                            stavka.BrojUskoroIstice++;
                            break;

                        case "NEMA_POLOZENE":
                            stavka.BrojBezEvidencije++;
                            break;
                    }
                }

                // =====================================================
                // 12. SORTIRANJE
                // =====================================================

                return rezultatPoKorisniku.Values
                    .OrderBy(x => x.Ime)
                    .ThenBy(x => x.Prezime)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Ostala polaganja: greška u koraku '{Korak}'.",
                    korak);

                throw new InvalidOperationException(
                    $"Ostala polaganja - korak '{korak}': " +
                    ex.GetBaseException().Message,
                    ex);
            }
        }


        // =====================================================
        // CUSTOM - PRONALAZAK SPORNIH KORISNIKA
        // =====================================================

        private async Task<List<ExpiringTrainingUserVM>>
            GetCustomSporneKorisnikeAsync()
        {
            var danas = DateTime.Today;
            var granicaIsteka = danas.AddDays(60);

            var korak = "Učitavanje Custom predmeta";

            try
            {
                // =============================================
                // 1. SVI AKTIVNI CUSTOM ZAPISI
                // =============================================

                var customZapisi = await _dbContext.KORISNIK_PREDMETI
                    .AsNoTracking()
                    .Where(x => x.AKTIVNO == "Y")
                    .Select(x => new
                    {
                        x.ID,
                        x.KORISNIK_ID,
                        x.PREDMET_ID,
                        x.DATUM_DODJELE,
                        x.POCETNO_STANJE,
                        x.POCETNI_DATUM_OBUKE,

                        TrajanjeObukeId =
                            x.PREDMET.TRAJANJE_OBUKE_ID,

                        V3ProgramId =
                            x.PREDMET.V3_ID_OBUKE
                    })
                    .ToListAsync();

                if (customZapisi.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // Jedan zapis po korisniku i predmetu.

                var customPredmeti = customZapisi
                    .GroupBy(x => new
                    {
                        x.KORISNIK_ID,
                        x.PREDMET_ID
                    })
                    .Select(g => g
                        .OrderByDescending(x => x.DATUM_DODJELE)
                        .ThenByDescending(x => x.ID)
                        .First())
                    .ToList();

                // =============================================
                // 2. AKTIVNI KORISNICI CUSTOM MATRICE
                // =============================================
                //
                // VAŽNO:
                // Ne koristimo korisnikIds.Contains().
                //
                // Umjesto liste ID-jeva koristimo SQL EXISTS.
                // =============================================

                korak = "Učitavanje aktivnih LMS korisnika";

                var korisnici = await _dbContext.KORISNICI
                    .AsNoTracking()
                    .Where(x =>
                        x.AKTIVAN == "Y" &&
                        _dbContext.KORISNIK_PREDMETI.Any(kp =>
                            kp.KORISNIK_ID == x.ID &&
                            kp.AKTIVNO == "Y"))
                    .Select(x => new
                    {
                        x.ID,
                        x.USER_ID,
                        x.IME,
                        x.PREZIME,
                        x.TIP_KORISNIKA_ID,
                        x.ACCESS_KEY
                    })
                    .ToListAsync();

                var korisniciById = korisnici
                    .ToDictionary(x => x.ID);

                // Izuzimamo zapise neaktivnih korisnika.

                var aktivniCustomPredmeti = customPredmeti
                    .Where(x =>
                        korisniciById.ContainsKey(x.KORISNIK_ID))
                    .ToList();

                if (aktivniCustomPredmeti.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // =============================================
                // 3. ŠIFRARNIK TRAJANJA OBUKA
                // =============================================

                korak = "Učitavanje šifrarnika trajanja obuke";

                var trajanjaObuka = await _dbContext.TRAJANJE_OBUKE
                    .AsNoTracking()
                    .ToDictionaryAsync(
                        x => x.ID,
                        x => x.VRIJEDNOST_MJ);

                // =============================================
                // 4. SVA USPJEŠNA LMS POLAGANJA
                // =============================================
                //
                // Gledamo uspješna polaganja za predmete
                // koji postoje u aktivnoj Custom matrici.
                //
                // Koristimo SQL EXISTS, bez lokalnih
                // kolekcija u EF upitu.
                // =============================================

                korak = "Učitavanje uspješnih LMS polaganja";

                var uspjesnaPolaganja =
                    await _dbContext.POLAGANJE_TESTA
                        .AsNoTracking()
                        .Where(x =>
                            x.IS_PASSED == "Y" &&
                            x.DATUM_ZAVRSETKA.HasValue &&
                            _dbContext.KORISNIK_PREDMETI.Any(kp =>
                                kp.KORISNIK_ID == x.KORISNIK_ID &&
                                kp.PREDMET_ID == x.Test.PREDMET_ID &&
                                kp.AKTIVNO == "Y"))
                        .Select(x => new
                        {
                            x.ID,
                            x.KORISNIK_ID,
                            PredmetId = x.Test.PREDMET_ID,
                            x.DATUM_ZAVRSETKA
                        })
                        .ToListAsync();

                // Posljednje uspješno polaganje
                // po korisniku i predmetu.

                var posljednjaUspjesnaPolaganja = uspjesnaPolaganja
                    .GroupBy(x => (
                        x.KORISNIK_ID,
                        x.PredmetId
                    ))
                    .ToDictionary(
                        g => g.Key,
                        g => g
                            .OrderByDescending(x => x.DATUM_ZAVRSETKA)
                            .ThenByDescending(x => x.ID)
                            .First()
                            .DATUM_ZAVRSETKA!.Value.Date
                    );

                // =============================================
                // 5. RAČUNANJE STATUSA CUSTOM OBUKA
                // =============================================
                //
                // Ista logika kao na Custom profilu.
                //
                // - početna evidencija
                // - posljednje uspješno LMS polaganje
                // - trajanje u mjesecima
                // - 0 mjeseci = neograničeno
                // =============================================

                korak = "Računanje statusa Custom obuka";

                var kandidati = new List<(
                    int KorisnikId,
                    int? V3ProgramId,
                    string Status
                )>();

                foreach (var predmet in aktivniCustomPredmeti)
                {
                    // -----------------------------------------
                    // 5.1. POSLJEDNJE USPJEŠNO POLAGANJE
                    // -----------------------------------------

                    DateTime? datumLms = null;

                    if (posljednjaUspjesnaPolaganja.TryGetValue(
                            (
                                predmet.KORISNIK_ID,
                                predmet.PREDMET_ID
                            ),
                            out var posljednjiDatum))
                    {
                        datumLms = posljednjiDatum;
                    }

                    // -----------------------------------------
                    // 5.2. POČETNA EVIDENCIJA
                    // -----------------------------------------

                    DateTime? inicijalniDatum =
                        predmet.POCETNO_STANJE == "IMA_VAZECU"
                            ? predmet.POCETNI_DATUM_OBUKE?.Date
                            : null;

                    // -----------------------------------------
                    // 5.3. MJERODAVNI DATUM
                    // -----------------------------------------

                    DateTime? datumPosljednjeObuke =
                        inicijalniDatum;

                    if (datumLms.HasValue &&
                        (!datumPosljednjeObuke.HasValue ||
                         datumLms.Value >= datumPosljednjeObuke.Value))
                    {
                        datumPosljednjeObuke = datumLms.Value;
                    }

                    // -----------------------------------------
                    // 5.4. NEMA VAŽEĆU OBUKU
                    // -----------------------------------------

                    if (!datumPosljednjeObuke.HasValue)
                    {
                        if (predmet.POCETNO_STANJE == "NEMA_VAZECU")
                        {
                            kandidati.Add((
                                predmet.KORISNIK_ID,
                                predmet.V3ProgramId,
                                "BEZ_EVIDENCIJE"
                            ));
                        }

                        continue;
                    }

                    // -----------------------------------------
                    // 5.5. TRAJANJE OBUKE
                    // -----------------------------------------

                    if (!predmet.TrajanjeObukeId.HasValue ||
                        !trajanjaObuka.TryGetValue(
                            predmet.TrajanjeObukeId.Value,
                            out var mjeseci) ||
                        mjeseci < 0)
                    {
                        // Trajanje nije definisano.
                        continue;
                    }

                    if (mjeseci == 0)
                    {
                        // Neograničeno važenje.
                        continue;
                    }

                    // -----------------------------------------
                    // 5.6. DATUM ISTEKA
                    // -----------------------------------------

                    var datumVaziDo =
                        datumPosljednjeObuke.Value
                            .Date
                            .AddMonths(mjeseci);

                    if (datumVaziDo < danas)
                    {
                        kandidati.Add((
                            predmet.KORISNIK_ID,
                            predmet.V3ProgramId,
                            "ISTEKLO"
                        ));
                    }
                    else if (datumVaziDo <= granicaIsteka)
                    {
                        kandidati.Add((
                            predmet.KORISNIK_ID,
                            predmet.V3ProgramId,
                            "USKORO"
                        ));
                    }
                }

                if (kandidati.Count == 0)
                {
                    return new List<ExpiringTrainingUserVM>();
                }

                // =============================================
                // 6. IZUZIMANJE PREDMETA IZ V3 MATRICE
                // =============================================
                //
                // Custom matrica ne smije ponovo prikazivati
                // predmet koji već pripada korisnikovoj V3.
                //
                // API provjeravamo samo kada je potrebna.
                // =============================================

                korak = "Provjera pripadnosti predmeta V3 matrici";

                var korisniciZaV3Provjeru = kandidati
                    .Where(x => x.V3ProgramId.HasValue)
                    .Select(x => x.KorisnikId)
                    .ToHashSet();

                var interniZaProvjeru = korisnici
                    .Where(x =>
                        korisniciZaV3Provjeru.Contains(x.ID) &&
                        x.TIP_KORISNIKA_ID == 1 &&
                        x.ACCESS_KEY.HasValue)
                    .ToList();

                var v3ProgramiPoKorisniku =
                    new Dictionary<int, HashSet<int>>();

                // Ograničavamo paralelne API pozive.

                using (var ogranicenje = new SemaphoreSlim(6))
                {
                    var zadaci = interniZaProvjeru
                        .Select(async korisnik =>
                        {
                            await ogranicenje.WaitAsync();

                            try
                            {
                                var matrica =
                                    await _v3MatrixApiService
                                        .GetMatrixByRadnikAsync(
                                            korisnik.ACCESS_KEY!.Value);

                                var programi =
                                    (matrica?.ProgramIds ?? new List<int>())
                                        .ToHashSet();

                                return (
                                    KorisnikId: korisnik.ID,
                                    Programi: programi
                                );
                            }
                            finally
                            {
                                ogranicenje.Release();
                            }
                        })
                        .ToList();

                    var rezultatiV3 =
                        await Task.WhenAll(zadaci);

                    foreach (var rezultat in rezultatiV3)
                    {
                        v3ProgramiPoKorisniku[rezultat.KorisnikId] =
                            rezultat.Programi;
                    }
                }

                // =============================================
                // 7. GRUPISANJE PO KORISNIKU
                // =============================================

                korak = "Grupisanje spornih Custom korisnika";

                var rezultatPoKorisniku =
                    new Dictionary<int, ExpiringTrainingUserVM>();

                foreach (var kandidat in kandidati)
                {
                    if (!korisniciById.TryGetValue(
                            kandidat.KorisnikId,
                            out var korisnik))
                    {
                        continue;
                    }

                    // Predmet već postoji u V3 matrici.

                    if (kandidat.V3ProgramId.HasValue &&
                        v3ProgramiPoKorisniku.TryGetValue(
                            kandidat.KorisnikId,
                            out var v3Programi) &&
                        v3Programi.Contains(
                            kandidat.V3ProgramId.Value))
                    {
                        continue;
                    }

                    // Jedan red po korisniku.

                    if (!rezultatPoKorisniku.TryGetValue(
                            kandidat.KorisnikId,
                            out var stavka))
                    {
                        stavka = new ExpiringTrainingUserVM
                        {
                            KorisnikId = korisnik.ID,
                            UserId = korisnik.USER_ID,
                            Ime = korisnik.IME ?? "",
                            Prezime = korisnik.PREZIME ?? ""
                        };

                        rezultatPoKorisniku.Add(
                            kandidat.KorisnikId,
                            stavka);
                    }

                    switch (kandidat.Status)
                    {
                        case "ISTEKLO":
                            stavka.BrojIsteklih++;
                            break;

                        case "USKORO":
                            stavka.BrojUskoroIstice++;
                            break;

                        case "BEZ_EVIDENCIJE":
                            stavka.BrojBezEvidencije++;
                            break;
                    }
                }

                // =============================================
                // 8. SORTIRANJE
                // =============================================

                return rezultatPoKorisniku.Values
                    .OrderBy(x => x.Ime)
                    .ThenBy(x => x.Prezime)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Custom matrica: greška u koraku '{Korak}'.",
                    korak);

                throw new InvalidOperationException(
                    $"Custom matrica - korak '{korak}': " +
                    ex.GetBaseException().Message,
                    ex);
            }
        }

        // =====================================================
        // V3 - PRONALAZAK SPORNIH KORISNIKA
        // =====================================================
        //
        // OVA METODA JE OSTAVLJENA KAO U TVOM KONTROLERU.
        // =====================================================

        private async Task<List<ExpiringTrainingUserVM>>
            GetV3SporneKorisnikeAsync()
        {
            var danas = DateTime.Today;
            var granicaIsteka = danas.AddDays(60);

            // =================================================
            // 1. AKTIVNI INTERNI LMS KORISNICI
            // =================================================

            var korisnici = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(x =>
                    x.AKTIVAN == "Y" &&
                    x.TIP_KORISNIKA_ID == 1 &&
                    x.ACCESS_KEY.HasValue)
                .Select(x => new
                {
                    x.ID,
                    x.USER_ID,
                    x.IME,
                    x.PREZIME,
                    x.ACCESS_KEY
                })
                .ToListAsync();

            var korisniciByAccessKey = korisnici
                .GroupBy(x => x.ACCESS_KEY!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.First()
                );

            // =================================================
            // 2. V3 PROGRAMI IZ LMS PREDMETA
            // =================================================

            var programIds = await _dbContext.PREDMETI
                .AsNoTracking()
                .Where(x =>
                    x.V3_ID_OBUKE.HasValue)
                .Select(x => x.V3_ID_OBUKE!.Value)
                .Distinct()
                .ToListAsync();

            // =================================================
            // 3. RJEČNIK SPORNIH KORISNIKA
            // =================================================

            var sporniKorisnici =
                new Dictionary<int, ExpiringTrainingUserVM>();

            // =================================================
            // 4. STATUSI RADNIKA ZA SVAKI V3 PROGRAM
            // =================================================

            foreach (var programId in programIds)
            {
                var apiResponse = await _v3MatrixApiService
                    .GetRadniciProgramStatusAsync(programId);

                if (apiResponse?.Users == null)
                {
                    throw new InvalidOperationException(
                        $"V3 API nije vratio statuse za program {programId}.");
                }

                var radnici = apiResponse.Users
                    .GroupBy(x => x.RadnikId)
                    .Select(g => g.First());

                foreach (var radnik in radnici)
                {
                    if (!korisniciByAccessKey.TryGetValue(
                            radnik.RadnikId,
                            out var korisnik))
                    {
                        continue;
                    }

                    // =========================================
                    // 5. STATUS OBUKE
                    // =========================================

                    var isteklo =
                        radnik.Isteklo ||
                        (
                            radnik.DatumVaziDo.HasValue &&
                            radnik.DatumVaziDo.Value.Date < danas
                        );

                    var nemaEvidencije =
                        !isteklo &&
                        !radnik.ImaDozvolu;

                    var uskoroIstice =
                        !isteklo &&
                        !nemaEvidencije &&
                        radnik.DatumVaziDo.HasValue &&
                        radnik.DatumVaziDo.Value.Date <= granicaIsteka;

                    if (!isteklo &&
                        !nemaEvidencije &&
                        !uskoroIstice)
                    {
                        continue;
                    }

                    // =========================================
                    // 6. JEDAN KORISNIK = JEDAN RED
                    // =========================================

                    if (!sporniKorisnici.TryGetValue(
                            korisnik.ID,
                            out var stavka))
                    {
                        stavka = new ExpiringTrainingUserVM
                        {
                            KorisnikId = korisnik.ID,
                            UserId = korisnik.USER_ID,
                            Ime = korisnik.IME ?? "",
                            Prezime = korisnik.PREZIME ?? ""
                        };

                        sporniKorisnici.Add(
                            korisnik.ID,
                            stavka);
                    }

                    // =========================================
                    // 7. BROJAČI STATUSA
                    // =========================================

                    if (isteklo)
                    {
                        stavka.BrojIsteklih++;
                    }
                    else if (nemaEvidencije)
                    {
                        stavka.BrojBezEvidencije++;
                    }
                    else if (uskoroIstice)
                    {
                        stavka.BrojUskoroIstice++;
                    }
                }
            }

            // =================================================
            // 8. SORTIRANJE
            // =================================================

            return sporniKorisnici.Values
                .OrderByDescending(x =>
                    x.BrojIsteklih +
                    x.BrojBezEvidencije)
                .ThenByDescending(x => x.BrojSpornih)
                .ThenBy(x => x.Prezime)
                .ThenBy(x => x.Ime)
                .ToList();
        }
    }
}
