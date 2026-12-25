using System.Net;
using System.Security.Cryptography;
using System.Text;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SIA.Sapio.LMS.Data.Context;
using SIA.Sapio.LMS.Data.Entities;

namespace SIA.Sapio_LMS.Services.Notifikacije
{
    // ================================================
    // DNEVNI ZBIRNI MAIL INSTRUKTORIMA
    // ================================================
    //
    // Svaki aktivni instruktor dobija najviše jedan mail
    // dnevno, grupisan po predmetima:
    //
    // - TEST_USKORO_ISTICE : 5 dana ili manje do DATUM_DO
    // - TEST_ISTEKAO       : prošao DATUM_DO
    // - ESEJ_CEKA_PREGLED  : polaganje u PENDING_REVIEW
    //                        (samo testovi s esejima)
    //
    // Svaka stavka se istom instruktoru šalje jednom
    // (POSLANE_NOTIFIKACIJE). Ako nema novih, nema maila.
    // ================================================
    public class InstruktorskeNotifikacijeJob
    {
        // Poseban Hangfire red: baza je zajednička, pa ovaj job
        // smije preuzeti samo server na kojem su notifikacije
        // uključene (vidi Program.cs).
        public const string HangfireRed = "notifikacije";

        public const string UskoroIstice = "TEST_USKORO_ISTICE";
        public const string Istekao = "TEST_ISTEKAO";
        public const string EsejCeka = "ESEJ_CEKA_PREGLED";

        public const int DanaPrijeIsteka = 5;

        // Koliko dana unazad se još šalje obavijest o isteku.
        // Novi instruktor tako ne dobija sve ranije istekle testove.
        private const int DanaNakonIsteka = 7;

        private readonly ApplicationDbContext _dbContext;
        private readonly EmailServiceClient _emailClient;
        private readonly InstruktorskeNotifikacijeOptions _options;
        private readonly ILogger<InstruktorskeNotifikacijeJob> _logger;

        public InstruktorskeNotifikacijeJob(
            ApplicationDbContext dbContext,
            EmailServiceClient emailClient,
            IOptions<InstruktorskeNotifikacijeOptions> options,
            ILogger<InstruktorskeNotifikacijeJob> logger)
        {
            _dbContext = dbContext;
            _emailClient = emailClient;
            _options = options.Value;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 60 * 10)]
        [AutomaticRetry(Attempts = 3)]
        public Task RunAsync()
        {
            return PosaljiAsync(DateTime.Now);
        }

        public async Task PosaljiAsync(DateTime now)
        {
            if (!_options.Ukljuceno)
                return;

            if (!_options.PocetakPrimjene.HasValue)
                throw new InvalidOperationException(
                    "InstruktorskeNotifikacije:PocetakPrimjene nije podešen.");

            var stavke = await DohvatiNoveStavkeAsync(
                now, _options.PocetakPrimjene.Value);

            var testniPrimalac = _options.TestniPrimalac?.Trim();
            var testniRezim = !string.IsNullOrEmpty(testniPrimalac);

            var poslano = 0;
            var neuspjelo = 0;

            foreach (var grupa in stavke.GroupBy(x => x.InstruktorId))
            {
                var instruktorStavke = grupa.ToList();
                var email = instruktorStavke[0].InstruktorEmail?.Trim();

                if (string.IsNullOrEmpty(email))
                {
                    _logger.LogWarning(
                        "Instruktor {KorisnikId} nema email adresu, notifikacija nije poslana.",
                        grupa.Key);

                    // U testnom režimu adresa instruktora se ne koristi.
                    if (!testniRezim)
                        continue;
                }

                try
                {
                    await PosaljiMailAsync(
                        new EmailRequest
                        {
                            To = { testniRezim ? testniPrimalac! : email! },
                            Subject = (testniRezim ? "[TEST] " : "") +
                                "Sapio LMS: Obavještenje za instruktore",
                            HtmlBody = NapraviHtml(instruktorStavke, now)
                        },
                        NapraviKljuc(grupa.Key, instruktorStavke, testniRezim, now));

                    if (!testniRezim)
                    {
                        _dbContext.POSLANE_NOTIFIKACIJE.AddRange(
                            instruktorStavke.Select(x => new PoslanaNotifikacija
                            {
                                KORISNIK_ID = x.InstruktorId,
                                TIP = x.Tip,
                                REFERENCA_ID = x.ReferencaId,
                                DATUM_SLANJA = now
                            }));

                        await _dbContext.SaveChangesAsync();
                    }

                    poslano++;
                }
                catch (Exception ex)
                {
                    // Greška kod jednog instruktora ne smije
                    // zaustaviti slanje ostalima.
                    neuspjelo++;
                    _dbContext.ChangeTracker.Clear();

                    _logger.LogError(
                        ex,
                        "Notifikacija instruktoru {KorisnikId} nije poslana.",
                        grupa.Key);
                }
            }

            _logger.LogInformation(
                "Instruktorske notifikacije: poslano {Poslano}, neuspjelo {Neuspjelo}, testni režim: {Testni}.",
                poslano, neuspjelo, testniRezim);

            // Hangfire ponavlja job; već poslane stavke su
            // evidentirane pa se ne šalju ponovo.
            if (neuspjelo > 0)
                throw new InvalidOperationException(
                    $"Broj instruktora kojima mail nije poslan: {neuspjelo}.");
        }

        private async Task PosaljiMailAsync(EmailRequest email, string kljuc)
        {
            try
            {
                await _emailClient.SendAsync(email, kljuc);
            }
            catch (HttpRequestException ex)
                when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                // Ključ označava tačno ovaj skup stavki. 409 znači da
                // je servis taj skup već primio (npr. aplikacija je
                // pala prije evidentiranja), pa ga ne šaljemo ponovo.
                _logger.LogWarning(
                    "EmailService je već primio mail s oznakom {Kljuc}.",
                    kljuc);
            }
        }

        private async Task<List<Stavka>> DohvatiNoveStavkeAsync(
            DateTime now, DateTime pocetakPrimjene)
        {
            var krajUpozorenja = now.Date.AddDays(DanaPrijeIsteka + 1);

            var najranijiIstek = now.Date.AddDays(-DanaNakonIsteka);
            if (najranijiIstek < pocetakPrimjene)
                najranijiIstek = pocetakPrimjene;

            // Ista pravila pristupa kao u instruktorskom dijelu.
            var instruktori = _dbContext.PREDMET_INSTRUKTORI
                .Where(x =>
                    x.AKTIVNO == "Y" &&
                    x.Predmet!.AKTIVNO == "Y" &&
                    x.Korisnik!.AKTIVAN == "Y")
                .Select(x => new
                {
                    x.PREDMET_ID,
                    PredmetNaziv = x.Predmet!.NAZIV,
                    x.KORISNIK_ID,
                    Email = x.Korisnik!.EMAIL
                })
                .Distinct();

            var uskoro = await (
                from t in _dbContext.TESTOVI
                join i in instruktori on t.PREDMET_ID equals i.PREDMET_ID
                where t.AKTIVNO == "Y" &&
                      t.STATUS == "ACTIVE" &&
                      t.DATUM_DO >= now &&
                      t.DATUM_DO < krajUpozorenja &&
                      !_dbContext.POSLANE_NOTIFIKACIJE.Any(n =>
                          n.KORISNIK_ID == i.KORISNIK_ID &&
                          n.TIP == UskoroIstice &&
                          n.REFERENCA_ID == t.ID)
                select new Stavka
                {
                    Tip = UskoroIstice,
                    ReferencaId = t.ID,
                    InstruktorId = i.KORISNIK_ID,
                    InstruktorEmail = i.Email,
                    PredmetId = i.PREDMET_ID,
                    PredmetNaziv = i.PredmetNaziv,
                    TestNaziv = t.NAZIV,
                    Datum = t.DATUM_DO
                }).ToListAsync();

            // ExpiredTestsArchiveJob istekle testove prebacuje u
            // ARCHIVED nakon DATUM_DO. Ako je arhiviranje bilo prije
            // DATUM_DO, uradio ga je instruktor i to preskačemo.
            var istekli = await (
                from t in _dbContext.TESTOVI
                join i in instruktori on t.PREDMET_ID equals i.PREDMET_ID
                where t.AKTIVNO == "Y" &&
                      (t.STATUS == "ACTIVE" ||
                       (t.STATUS == "ARCHIVED" &&
                        t.DATUM_IZMJENE >= t.DATUM_DO)) &&
                      t.DATUM_DO < now &&
                      t.DATUM_DO >= najranijiIstek &&
                      !_dbContext.POSLANE_NOTIFIKACIJE.Any(n =>
                          n.KORISNIK_ID == i.KORISNIK_ID &&
                          n.TIP == Istekao &&
                          n.REFERENCA_ID == t.ID)
                select new Stavka
                {
                    Tip = Istekao,
                    ReferencaId = t.ID,
                    InstruktorId = i.KORISNIK_ID,
                    InstruktorEmail = i.Email,
                    PredmetId = i.PREDMET_ID,
                    PredmetNaziv = i.PredmetNaziv,
                    TestNaziv = t.NAZIV,
                    Datum = t.DATUM_DO
                }).ToListAsync();

            // PENDING_REVIEW dobijaju samo polaganja s esejskim
            // pitanjima, i kod ručne i kod automatske predaje.
            var eseji = await (
                from p in _dbContext.POLAGANJE_TESTA
                join i in instruktori on p.Test!.PREDMET_ID equals i.PREDMET_ID
                where p.STATUS == "PENDING_REVIEW" &&
                      !_dbContext.POSLANE_NOTIFIKACIJE.Any(n =>
                          n.KORISNIK_ID == i.KORISNIK_ID &&
                          n.TIP == EsejCeka &&
                          n.REFERENCA_ID == p.ID)
                select new Stavka
                {
                    Tip = EsejCeka,
                    ReferencaId = p.ID,
                    InstruktorId = i.KORISNIK_ID,
                    InstruktorEmail = i.Email,
                    PredmetId = i.PREDMET_ID,
                    PredmetNaziv = i.PredmetNaziv,
                    TestNaziv = p.Test!.NAZIV,
                    StudentIme = p.Korisnik!.IME,
                    StudentPrezime = p.Korisnik!.PREZIME,
                    Datum = p.DATUM_ZAVRSETKA ?? p.DATUM_POCETKA
                }).ToListAsync();

            return uskoro.Concat(istekli).Concat(eseji).ToList();
        }

        // Ključ zavisi samo od instruktora i skupa stavki, pa je
        // pri ponavljanju isti. Testni mailovi imaju svoj, dnevni.
        private static string NapraviKljuc(
            int instruktorId,
            List<Stavka> stavke,
            bool testniRezim,
            DateTime now)
        {
            var sadrzaj = string.Join(
                "|",
                stavke
                    .Select(x => $"{x.Tip}:{x.ReferencaId}")
                    .OrderBy(x => x, StringComparer.Ordinal));

            var hash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(sadrzaj)))[..32];

            return testniRezim
                ? $"lms-test-{now:yyyyMMdd}-{instruktorId}-{hash}"
                : $"lms-instruktor-{instruktorId}-{hash}";
        }

        private string NapraviHtml(List<Stavka> stavke, DateTime now)
        {
            var html = new StringBuilder();

            html.Append("<div style=\"font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933\">");
            html.Append("<p>Poštovani,</p><p>nove obavijesti za predmete na kojima ste instruktor:</p>");

            foreach (var predmet in stavke
                .GroupBy(x => new { x.PredmetId, x.PredmetNaziv })
                .OrderBy(x => x.Key.PredmetNaziv))
            {
                html.Append("<h3 style=\"margin:24px 0 8px;border-bottom:1px solid #d5dbe1;padding-bottom:4px\">Predmet: ")
                    .Append(Enkodiraj(predmet.Key.PredmetNaziv))
                    .Append("</h3>");

                DodajGrupu(html, "Testovi koji uskoro ističu", predmet, UskoroIstice, x =>
                    $"{Link("SubjectTests", x)} - važi do {x.Datum:dd.MM.yyyy HH:mm} ({PreostaloDana(x.Datum, now)})");

                DodajGrupu(html, "Istekli testovi", predmet, Istekao, x =>
                    $"{Link("SubjectTests", x)} - važio do {x.Datum:dd.MM.yyyy HH:mm}");

                DodajGrupu(html, "Esejski odgovori čekaju pregled", predmet, EsejCeka, x =>
                    $"{Enkodiraj($"{x.StudentIme} {x.StudentPrezime}".Trim())}, " +
                    $"{Link("TestResults", x)} - završeno {x.Datum:dd.MM.yyyy HH:mm}");
            }

            html.Append("<p style=\"margin-top:28px;color:#687480;font-size:12px\">Ovo je automatska poruka sistema Sapio LMS.</p></div>");

            return html.ToString();
        }

        private static void DodajGrupu(
            StringBuilder html,
            string naslov,
            IEnumerable<Stavka> stavke,
            string tip,
            Func<Stavka, string> prikaz)
        {
            var redovi = stavke
                .Where(x => x.Tip == tip)
                .OrderBy(x => x.Datum)
                .ToList();

            if (redovi.Count == 0)
                return;

            html.Append("<p style=\"margin:12px 0 4px\"><strong>")
                .Append(naslov)
                .Append("</strong></p><ul style=\"margin:0\">");

            foreach (var red in redovi)
                html.Append("<li>").Append(prikaz(red)).Append("</li>");

            html.Append("</ul>");
        }

        // Naziv testa, kao link ako je podešena adresa aplikacije.
        private string Link(string kontroler, Stavka stavka)
        {
            var naziv = Enkodiraj(stavka.TestNaziv);
            var baza = _options.AplikacijaUrl?.Trim().TrimEnd('/');

            if (string.IsNullOrEmpty(baza))
                return naziv;

            var url = $"{baza}/Instructor/{kontroler}/Details/{stavka.ReferencaId}";

            return $"<a href=\"{Enkodiraj(url)}\">{naziv}</a>";
        }

        private static string PreostaloDana(DateTime datumDo, DateTime now)
        {
            var dana = (datumDo.Date - now.Date).Days;

            return dana switch
            {
                0 => "ističe danas",
                1 => "ističe sutra",
                _ => $"još {dana} dana"
            };
        }

        private static string Enkodiraj(string? tekst)
        {
            return WebUtility.HtmlEncode(tekst ?? "");
        }

        private sealed class Stavka
        {
            public string Tip { get; set; } = "";
            public int ReferencaId { get; set; }
            public int InstruktorId { get; set; }
            public string? InstruktorEmail { get; set; }
            public int PredmetId { get; set; }
            public string PredmetNaziv { get; set; } = "";
            public string TestNaziv { get; set; } = "";
            public string? StudentIme { get; set; }
            public string? StudentPrezime { get; set; }
            public DateTime Datum { get; set; }
        }
    }
}
