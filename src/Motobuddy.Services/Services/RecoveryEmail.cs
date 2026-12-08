using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;

namespace Motobuddy.Services.Services;

public sealed class RecoveryEmail(IConfiguration configuration)
{
    private readonly string? host = configuration["Smtp:Host"];
    private readonly string? sender = configuration["Smtp:Sender"];
    private readonly int port = configuration.GetValue("Smtp:Port", 587);
    private readonly bool ssl = configuration.GetValue("Smtp:UseSsl", true);
    private readonly string? username = configuration["Smtp:Username"];
    private readonly string? password = configuration["Smtp:Password"];

    public bool IsConfigured => !string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(sender);

    public async Task SendAsync(string recipient, string code, CancellationToken ct)
    {
        using var client = new SmtpClient(host!, port) { EnableSsl = ssl };
        if (!string.IsNullOrWhiteSpace(username))
            client.Credentials = new NetworkCredential(username, password);
        using var message = new MailMessage(sender!, recipient, "MotoBuddy password recovery",
            $"Enter this code in MotoBuddy to reset your password. It expires in 20 minutes.\n\n{code}");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try { await client.SendMailAsync(message, timeout.Token); }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new SmtpException("Password recovery email timed out.", ex);
        }
    }
}
