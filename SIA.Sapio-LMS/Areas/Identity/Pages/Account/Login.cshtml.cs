#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Identity;
using SIA.Sapio_LMS.Helpers;

namespace SIA.Sapio_LMS.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<LoginModel> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _dbContext;

        public LoginModel(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ILogger<LoginModel> logger,
            ApplicationDbContext dbContext)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
            _dbContext = dbContext;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required]
            [Display(Name = "Email ili ime i prezime")]
            public string LoginIdentifier { get; set; }

            [Display(Name = "Ime oca")]
            public string FatherName { get; set; }

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }

            public bool RequireFatherName { get; set; }
        }

        public async Task OnGetAsync(string returnUrl = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl ??= Url.Content("~/");

            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
            ReturnUrl = returnUrl;

            Input ??= new InputModel();
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (!ModelState.IsValid)
            {
                return Page();
            }

            var identifier = Input.LoginIdentifier?.Trim();
            if (string.IsNullOrWhiteSpace(identifier))
            {
                ModelState.AddModelError(string.Empty, "Unesite email ili ime i prezime.");
                return Page();
            }

            ApplicationUser user = null;

            // 1. EMAIL LOGIN
            if (identifier.Contains("@"))
            {
                user = await _userManager.FindByEmailAsync(identifier);
            }
            else
            {
                // 2. IME + PREZIME LOGIN
                var parts = identifier
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .ToList();

                if (parts.Count < 2)
                {
                    ModelState.AddModelError(string.Empty, "Unesite ime i prezime (prvo ime, pa prezime) ili email adresu.");
                    return Page();
                }

                // Poređenje ne zavisi od velikih/malih slova
                // ni od naših slova (č, ć, š, ž, đ): "Nikic" = "Nikić".
                var unosPuni = NameNormalizer.Normalize(identifier);
                var ime = NameNormalizer.Normalize(parts.First());
                var prezime = NameNormalizer.Normalize(parts.Last());

                var aktivniKorisnici = await _dbContext.KORISNICI
                    .AsNoTracking()
                    .Where(x =>
                        x.AKTIVAN == "Y" &&
                        x.USER_ID != null &&
                        x.IME != null &&
                        x.PREZIME != null)
                    .Select(x => new
                    {
                        x.USER_ID,
                        x.IME,
                        x.PREZIME,
                        x.IME_OCA
                    })
                    .ToListAsync();

                // Redoslijed: prvo IME, pa PREZIME.
                // Podržana su i dvostruka imena/prezimena
                // (npr. "Ana Marija Kovač") preko punog poređenja.
                bool Odgovara(string dbIme, string dbPrezime, string prvi, string zadnji, string puni)
                {
                    var normIme = NameNormalizer.Normalize(dbIme);
                    var normPrezime = NameNormalizer.Normalize(dbPrezime);

                    return (normIme == prvi && normPrezime == zadnji) ||
                           $"{normIme} {normPrezime}" == puni;
                }

                var kandidati = aktivniKorisnici
                    .Where(x => Odgovara(x.IME, x.PREZIME, ime, prezime, unosPuni))
                    .ToList();

                if (!string.IsNullOrWhiteSpace(Input.FatherName))
                {
                    var fatherName = NameNormalizer.Normalize(Input.FatherName);

                    kandidati = kandidati
                        .Where(x => !string.IsNullOrWhiteSpace(x.IME_OCA) &&
                                    NameNormalizer.Normalize(x.IME_OCA) == fatherName)
                        .ToList();
                }

                if (kandidati.Count == 0)
                {
                    // Provjera obrnutog redoslijeda (prezime pa ime),
                    // da korisniku jasno kažemo šta je pogrešno.
                    var obrnutiPuni = string.Join(" ",
                        unosPuni.Split(' ').Reverse());

                    var postojiObrnuto = aktivniKorisnici.Any(x =>
                        Odgovara(x.IME, x.PREZIME, prezime, ime, obrnutiPuni));

                    ModelState.AddModelError(
                        string.Empty,
                        postojiObrnuto
                            ? "Upišite prvo ime, pa prezime (npr. Niko Nikić, a ne Nikić Niko)."
                            : "Korisnik nije pronađen. Provjerite da ste upisali prvo ime, pa prezime.");

                    return Page();
                }

                if (kandidati.Count > 1 && string.IsNullOrWhiteSpace(Input.FatherName))
                {
                    Input.RequireFatherName = true;
                    ModelState.AddModelError(string.Empty, "Postoji više korisnika sa istim imenom i prezimenom. Unesite i ime oca.");
                    return Page();
                }

                if (kandidati.Count > 1)
                {
                    Input.RequireFatherName = true;
                    ModelState.AddModelError(string.Empty, "Nije moguće jednoznačno odrediti korisnika. Provjerite ime oca.");
                    return Page();
                }

                var userId = kandidati.First().USER_ID;
                user = await _userManager.FindByIdAsync(userId);
            }

            if (user == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Neispravni podaci za prijavu.");

                return Page();
            }

            /*
             * ============================================================
             * PROVJERA STATUSA IDENTITY KORISNIKA
             * ============================================================
             */

            if (!user.IsActive || user.IsDeleted)
            {
                _logger.LogWarning(
                    "Odbijena prijava neaktivnog korisnika USER_ID={UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Korisnički račun nije aktivan.");

                return Page();
            }

            /*
             * ============================================================
             * PROVJERA STATUSA U TABELI KORISNICI
             * ============================================================
             *
             * Ako korisnik ima lokalni zapis, mora biti aktivan.
             * Ako još nema KORISNICI zapis (npr. početna registracija),
             * ne blokiramo prijavu samo zbog nepostojanja tog zapisa.
             */

            var lokalniStatusi = await _dbContext.KORISNICI
                .AsNoTracking()
                .Where(x => x.USER_ID == user.Id)
                .Select(x => x.AKTIVAN)
                .ToListAsync();

            if (lokalniStatusi.Any(x => x != "Y"))
            {
                _logger.LogWarning(
                    "Odbijena prijava zbog neaktivnog poslovnog statusa USER_ID={UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Korisnički račun nije aktivan.");

                return Page();
            }

            /*
             * ============================================================
             * PROVJERA LOZINKE
             * ============================================================
             */

            var result = await _signInManager.CheckPasswordSignInAsync(
                user,
                Input.Password,
                lockoutOnFailure: false);

            if (result.Succeeded)
            {
                await _signInManager.SignInAsync(user, Input.RememberMe);
                _logger.LogInformation("User logged in.");

                if (await _userManager.IsInRoleAsync(user, "Admin"))
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                }

                if (await _userManager.IsInRoleAsync(user, "Instruktor"))
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Instructor" });
                }

                if (await _userManager.IsInRoleAsync(user, "Student"))
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Student" });
                }

                return LocalRedirect(returnUrl);
            }

            if (result.RequiresTwoFactor)
            {
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("User account locked out.");
                return RedirectToPage("./Lockout");
            }

            ModelState.AddModelError(string.Empty, "Neispravna lozinka.");
            return Page();
        }
    }
}