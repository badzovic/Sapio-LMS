using System.Net;
using System.Text.Json;

namespace SIA.Sapio_LMS.Services.Notifikacije
{
    public class EmailRequest
    {
        public List<string> To { get; set; } = new();
        public string Subject { get; set; } = "";
        public string? HtmlBody { get; set; }
    }

    // Klijent za centralni EmailService (POST /api/v1/emails).
    //
    // Adresu pošiljaoca određuje API ključ. Adresa servisa i
    // ključ se postavljaju u Program.cs (sekcija EmailService).
    public class EmailServiceClient
    {
        private const int MaxPokusaja = 3;

        private readonly HttpClient _http;
        private readonly ILogger<EmailServiceClient> _logger;

        public EmailServiceClient(
            HttpClient http,
            ILogger<EmailServiceClient> logger)
        {
            _http = http;
            _logger = logger;
        }

        // idempotencyKey: isti ključ = primalac dobija samo jedan
        // mail, i kada se poziv ponovi. Najviše 100 znakova.
        //
        // Baca HttpRequestException (sa StatusCode) ako servis
        // odbije poruku ili ostane nedostupan.
        public async Task SendAsync(EmailRequest email, string idempotencyKey)
        {
            for (var pokusaj = 1; ; pokusaj++)
            {
                try
                {
                    using var request = new HttpRequestMessage(
                        HttpMethod.Post, "api/v1/emails")
                    {
                        Content = JsonContent.Create(
                            email,
                            options: new JsonSerializerOptions(
                                JsonSerializerDefaults.Web))
                    };

                    request.Headers.Add("Idempotency-Key", idempotencyKey);

                    using var response = await _http.SendAsync(request);

                    if (response.IsSuccessStatusCode)
                        return;

                    // Tijelo odgovora ne upisujemo u izuzetak jer
                    // može sadržavati adrese primalaca.
                    throw new HttpRequestException(
                        $"EmailService je vratio status {(int)response.StatusCode}.",
                        null,
                        response.StatusCode);
                }
                catch (Exception ex) when (
                    pokusaj < MaxPokusaja && JePrivremena(ex))
                {
                    _logger.LogWarning(
                        "EmailService: pokušaj {Pokusaj} nije uspio ({Greska}).",
                        pokusaj,
                        ex.Message);

                    await Task.Delay(TimeSpan.FromSeconds(2 * pokusaj));
                }
            }
        }

        private static bool JePrivremena(Exception ex)
        {
            return ex switch
            {
                TaskCanceledException => true,
                HttpRequestException { StatusCode: null } => true,
                HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => true,
                HttpRequestException http => (int)http.StatusCode!.Value >= 500,
                _ => false
            };
        }
    }
}
