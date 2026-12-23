using Khayaal.Infrastructure.Storage;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Khayaal.Infrastructure.Mail;

public sealed class MailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Khayaal";
    /// <summary>Where people open the app, used in links. Never taken from a request, which could be forged.</summary>
    public string SiteAddress { get; set; } = "";

    public bool HasServer => Host.Length > 0;
    public string Sender => FromAddress.Length > 0 ? FromAddress : User;
}

public sealed record Email(string To, string Subject, string Html, string Text);

public interface IEmailSender
{
    bool Available { get; }
    Task SendAsync(Email email, CancellationToken ct);
}

public sealed class SmtpEmailSender(IOptions<MailOptions> options) : IEmailSender
{
    private readonly MailOptions _o = options.Value;
    public bool Available => _o.HasServer && _o.Sender.Length > 0 && _o.SiteAddress.Length > 0;

    public async Task SendAsync(Email email, CancellationToken ct)
    {
        using var client = new SmtpClient { Timeout = 20_000 };
        // Always encrypted: port 465 from the first byte, any other port by STARTTLS or not at all.
        await client.ConnectAsync(_o.Host, _o.Port, _o.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        if (_o.User.Length > 0) await client.AuthenticateAsync(_o.User, _o.Password, ct);
        var sent = await client.SendAsync(new SendRequest(Build(email, _o)), ct);
        await client.DisconnectAsync(true, ct);
        if (sent.RejectedRecipients.Count > 0) throw new InvalidOperationException("The mail server refused the address.");
    }

    internal static MimeMessage Build(Email email, MailOptions o)
    {
        var message = new MimeMessage { Subject = email.Subject, Body = new BodyBuilder { HtmlBody = email.Html, TextBody = email.Text }.ToMessageBody() };
        message.From.Add(new MailboxAddress(o.FromName, o.Sender.Length > 0 ? o.Sender : "khayaal@localhost"));
        message.To.Add(new MailboxAddress("", email.To));
        return message;
    }
}

/// <summary>For development: saves each email as a file, so nothing is ever sent by accident.</summary>
public sealed class FileEmailSender(StorageRoot root, IOptions<MailOptions> options, TimeProvider clock) : IEmailSender
{
    public bool Available => options.Value.SiteAddress.Length > 0;

    public async Task SendAsync(Email email, CancellationToken ct)
    {
        Directory.CreateDirectory(root.Emails);
        var name = $"{clock.GetUtcNow():yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
        var draft = Path.Combine(root.Emails, name + ".tmp");
        await SmtpEmailSender.Build(email, options.Value).WriteToAsync(draft, ct);
        File.Move(draft, Path.ChangeExtension(draft, ".eml"));
    }
}
