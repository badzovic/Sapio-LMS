
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using System.Security.Claims;

namespace SIA.Sapio_LMS.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class OtherTrainingsMatrixController : BaseAdminController
    {
        private readonly ApplicationDbContext _dbContext;

        public OtherTrainingsMatrixController(
            ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(
            int userId,
            int predmetId,
            string? returnUrl)
        {
            if (userId <= 0 || predmetId <= 0)
                return BadRequest();

            // =====================================================
            // 1. PRONALAZIMO ZAPIS U OSTALOJ MATRICI
            // =====================================================

            var zapis = await _dbContext.OSTALE_OBUKE_MATRICA
                .FirstOrDefaultAsync(x =>
                    x.KORISNIK_ID == userId &&
                    x.PREDMET_ID == predmetId);

            if (zapis == null)
            {
                TempData["OtherTrainingErrorMessage"] =
                    "Obuka nije pronađena u Ostaloj matrici.";
            }
            else if (zapis.AKTIVNO == "N")
            {
                TempData["OtherTrainingErrorMessage"] =
                    "Obuka je već deaktivirana.";
            }
            else
            {
                // =====================================================
                // 2. PROVJERA NERIJEŠENIH POLAGANJA
                // =====================================================
                //
                // Ne dozvoljavamo uklanjanje iz matrice ako
                // korisnik trenutno polaže test iz ovog predmeta
                // ili postoji pokušaj koji čeka ocjenjivanje.
                //
                // Provjera obuhvata sve testove ovog predmeta.
                // =====================================================

                var polaganjaPredmeta = await _dbContext.POLAGANJE_TESTA
                    .AsNoTracking()
                    .Where(x =>
                        x.KORISNIK_ID == userId &&
                        x.Test.PREDMET_ID == predmetId)
                    .Select(x => new
                    {
                        x.DODIJELJENI_TEST_ID,
                        x.STATUS
                    })
                    .ToListAsync();

                var imaPolaganjeUToku = polaganjaPredmeta
                    .Any(x => x.STATUS == "IN_PROGRESS");

                var cekaOcjenjivanje = polaganjaPredmeta
                    .Any(x => x.STATUS == "PENDING_REVIEW");

                if (imaPolaganjeUToku || cekaOcjenjivanje)
                {
                    TempData["OtherTrainingErrorMessage"] =
                        imaPolaganjeUToku
                            ? "Obuku nije moguće ukloniti iz matrice " +
                              "jer korisnik ima polaganje u toku."
                            : "Obuku nije moguće ukloniti iz matrice " +
                              "jer postoji polaganje koje čeka ocjenjivanje.";
                }
                else
                {
                    // =====================================================
                    // 3. DOHVAT AKTIVNIH DODJELA TESTOVA PREDMETA
                    // =====================================================
                    //
                    // Obuhvatamo sve aktivne dodjele svih testova
                    // koji pripadaju konkretnom predmetu.
                    // =====================================================

                    var aktivneDodjele = await _dbContext.DODIJELJENI_TESTOVI
                        .Where(x =>
                            x.KORISNIK_ID == userId &&
                            x.AKTIVNO == "Y" &&
                            x.TEST.PREDMET_ID == predmetId)
                        .ToListAsync();

                    // Dodjele na kojima postoji barem jedan
                    // stvarni pokušaj, uključujući završene.
                    //
                    // Njihov historijski STATUS ne mijenjamo.

                    var dodjeleSaPokusajima = polaganjaPredmeta
                        .Where(x =>
                            x.DODIJELJENI_TEST_ID.HasValue &&
                            x.STATUS != "CANCELLED")
                        .Select(x => x.DODIJELJENI_TEST_ID!.Value)
                        .ToHashSet();

                    var now = DateTime.Now;

                    int brojPonistenihDodjela = 0;
                    int brojDeaktiviranihDodjela = 0;

                    // =====================================================
                    // 4. DEAKTIVACIJA AKTIVNIH DODJELA
                    // =====================================================

                    foreach (var dodjela in aktivneDodjele)
                    {
                        // Dodjela više nije aktivna.
                        dodjela.AKTIVNO = "N";
                        dodjela.DATUM_IZMJENE = now;

                        // Ako nema stvarnih pokušaja polaganja,
                        // označavamo dodjelu kao poništenu.
                        if (!dodjeleSaPokusajima.Contains(dodjela.ID))
                        {
                            dodjela.STATUS = "PONISTENO";
                            brojPonistenihDodjela++;
                        }
                        else
                        {
                            // Postoje raniji pokušaji.
                            // Čuvamo postojeći status dodjele.
                            brojDeaktiviranihDodjela++;
                        }
                    }

                    // =====================================================
                    // 5. DEAKTIVACIJA PREDMETA U OSTALOJ MATRICI
                    // =====================================================

                    zapis.AKTIVNO = "N";

                    zapis.DATUM_DEAKTIVACIJE = now;
                    zapis.DATUM_IZMJENE = now;

                    zapis.DEAKTIVIRAO_USER_ID =
                        User.FindFirstValue(ClaimTypes.NameIdentifier);

                    // =====================================================
                    // 6. SNIMANJE SVIH PROMJENA
                    // =====================================================
                    //
                    // Jedan SaveChangesAsync:
                    // - deaktivira predmet iz matrice
                    // - deaktivira pripadajuće dodjele
                    // - poništava dodjele bez polaganja
                    //
                    // Historija polaganja se ne mijenja.
                    // =====================================================

                    await _dbContext.SaveChangesAsync();

                    TempData["OtherTrainingSuccessMessage"] =
                        "Obuka je uspješno uklonjena iz Ostale matrice. " +
                        $"Poništenih dodjela: {brojPonistenihDodjela}. " +
                        $"Deaktiviranih dodjela s historijom: " +
                        $"{brojDeaktiviranihDodjela}. " +
                        "Historija polaganja je sačuvana.";
                }
            }

            // =====================================================
            // 7. POVRATAK NA PROFIL KORISNIKA
            // =====================================================

            if (!string.IsNullOrWhiteSpace(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return Redirect("~/");
        }

    }
}
