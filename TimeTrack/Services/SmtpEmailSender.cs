using System.Net;
using System.Net.Mail;

namespace TimeTrack.Web.Services;

public sealed class SmtpEmailSender
{
    private readonly IConfiguration _configuration;

    public SmtpEmailSender(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task SendAsync(string recipient, string subject, string body)
    {
        var host = _configuration["Email:SmtpHost"];
        var username = _configuration["Email:SmtpUsername"];
        var password = _configuration["Email:SmtpPassword"];
        var fromAddressValue = _configuration["Email:FromAddress"];
        var fromName = _configuration["Email:FromName"] ?? "TimeTrack";
        var port = int.TryParse(_configuration["Email:SmtpPort"], out var configuredPort) ? configuredPort : 587;
        var enableSsl = !bool.TryParse(_configuration["Email:EnableSsl"], out var configuredEnableSsl) || configuredEnableSsl;

        if (string.IsNullOrWhiteSpace(host)
            || host.Contains("://", StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(username)
            || string.IsNullOrWhiteSpace(password)
            || port is < 1 or > 65535
            || !MailAddress.TryCreate(fromAddressValue, out var senderAddress)
            || !MailAddress.TryCreate(recipient, out var recipientAddress))
        {
            throw new InvalidOperationException("Password recovery email settings are missing or invalid. Configure a valid SMTP host, port, credentials, and sender address.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(senderAddress.Address, fromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        message.To.Add(recipientAddress);

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, password)
        };

        await client.SendMailAsync(message);
    }
}
