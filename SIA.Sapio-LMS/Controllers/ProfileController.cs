using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Identity;
using SIA.Sapio_LMS.Models;
using System.ComponentModel.DataAnnotations;

namespace SIA.Sapio_LMS.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _dbContext;

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext dbContext)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _dbContext = dbContext;
        }

        // ============================================================
        // MOJ PROFIL
        // ============================================================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return NotFound();

            var model = await BuildProfileAsync(user);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            [Bind(Prefix = "PromjenaLozinke")] ChangePasswordVM model)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return NotFound();

            string? greska = null;

            if (!ModelState.IsValid)
            {
                greska = "Molimo popunite sva polja.";
            }
            else if (model.NovaLozinka != model.PotvrdaLozinke)
            {
                greska = "Nova lozinka i potvrda lozinke se ne poklapaju.";
            }
            else if (model.NovaLozinka == model.TrenutnaLozinka)
            {
                greska = "Nova lozinka mora biti različita od trenutne.";
            }
            else if (SIA.Sapio_LMS.Helpers.DefaultPassword.IsDefault(model.NovaLozinka))
            {
                greska = "Nova lozinka ne smije biti početna lozinka sistema.";
            }

            if (greska == null)
            {
                var result = await _userManager.ChangePasswordAsync(
                    user,
                    model.TrenutnaLozinka,
                    model.NovaLozinka);

                if (!result.Succeeded)
                {
                    greska = string.Join(" ",
                        result.Errors.Select(e => e.Description));
                }
            }

            if (greska != null)
            {
                TempData["ImportErrors"] = greska;
                return RedirectToAction(nameof(Index));
            }

            if (user.MustChangePassword)
            {
                user.MustChangePassword = false;
                await _userManager.UpdateAsync(user);
            }

            // Promjena lozinke mijenja security stamp;
            // osvježavamo prijavu da korisnik ostane prijavljen.
            await _signInManager.RefreshSignInAsync(user);

            TempData["ImportMessage"] = "Lozinka je uspješno promijenjena.";

            return RedirectToAction(nameof(Index));
        }

        private async Task<UserProfileVM> BuildProfileAsync(ApplicationUser user)
        {
            var lokalni = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(x => x.USER_ID == user.Id)
                .Select(x => new
                {
                    Kompanija = x.Kompanija != null
                        ? x.Kompanija.NAZIV
                        : x.KOMPANIJA,
                    TipKorisnika = _dbContext.TIPOVI_KORISNIKA
                        .Where(t => t.ID == x.TIP_KORISNIKA_ID)
                        .Select(t => t.Naziv)
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync();

            var uloge = await _userManager.GetRolesAsync(user);

            return new UserProfileVM
            {
                ImePrezime = $"{user.FirstName} {user.LastName}".Trim(),
                Email = user.Email,
                KorisnickoIme = user.UserName,
                Kompanija = lokalni?.Kompanija,
                TipKorisnika = lokalni?.TipKorisnika,
                Uloge = uloge.OrderBy(x => x).ToList(),
                DatumKreiranja = user.CreatedAt.ToLocalTime()
            };
        }

        public class ForceChangePasswordVM
        {
            [Required(ErrorMessage = "Novi password je obavezan.")]
            public string NewPassword { get; set; } = string.Empty;

            [Required(ErrorMessage = "Potvrda passworda je obavezna.")]
            public string ConfirmPassword { get; set; } = string.Empty;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForceChangePassword([FromForm] ForceChangePasswordVM model)
        {
            if (!ModelState.IsValid)
            {
                return Json(new
                {
                    success = false,
                    message = "Molimo popunite sva polja."
                });
            }

            if (model.NewPassword != model.ConfirmPassword)
            {
                return Json(new
                {
                    success = false,
                    message = "Password i potvrda passworda se ne poklapaju."
                });
            }

            if (SIA.Sapio_LMS.Helpers.DefaultPassword.IsDefault(model.NewPassword))
            {
                return Json(new
                {
                    success = false,
                    message = "Novi password ne smije biti početna lozinka sistema."
                });
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Korisnik nije pronađen."
                });
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);

            if (!result.Succeeded)
            {
                return Json(new
                {
                    success = false,
                    message = string.Join(" ", result.Errors.Select(e => e.Description))
                });
            }

            user.MustChangePassword = false;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                return Json(new
                {
                    success = false,
                    message = "Password je promijenjen, ali spremanje korisničkog statusa nije uspjelo."
                });
            }

            return Json(new
            {
                success = true,
                message = "Password je uspješno promijenjen."
            });
        }
    }
}