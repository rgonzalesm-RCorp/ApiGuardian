using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace CleanDapperApi.Api.Controllers;

/// <summary>Webhook de WhatsApp Cloud API (Meta). La misma URL atiende la verificación (GET) y los eventos (POST).</summary>
[ApiController]
[Route("api/[controller]")]
public class WhatsappWebhookController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<WhatsappWebhookController> _logger;

    public WhatsappWebhookController(IConfiguration configuration, ILogger<WhatsappWebhookController> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    // Meta exige que se devuelva hub.challenge tal cual, en texto plano.
    [HttpGet]
    public IActionResult Verificar(
        [FromQuery(Name = "hub.mode")] string? modo,
        [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        var tokenEsperado = _configuration["Whatsapp:VerifyToken"];
        if (string.IsNullOrWhiteSpace(tokenEsperado))
        {
            _logger.LogError("Webhook WhatsApp: falta configurar Whatsapp:VerifyToken.");
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (modo != "subscribe" || string.IsNullOrEmpty(challenge) || !TokenValido(token, tokenEsperado))
        {
            _logger.LogWarning("Webhook WhatsApp: verificación rechazada.");
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        _logger.LogInformation("Webhook WhatsApp: verificación correcta.");
        return Content(challenge, "text/plain");
    }

    // Por ahora solo confirma la recepción. Antes de procesar eventos se debe validar X-Hub-Signature-256.
    [HttpPost]
    public IActionResult Recibir()
    {
        _logger.LogInformation("Webhook WhatsApp: evento recibido.");
        return Ok();
    }

    private static bool TokenValido(string? recibido, string esperado) =>
        recibido is not null &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(recibido), Encoding.UTF8.GetBytes(esperado));
}
