using System.Net;
using System.Text;
using MimeKit;
using MimeKit.Utils;

namespace OfficeBooking.Email;

/// <summary>
/// The layout of a message: the logo, a greeting, a sentence, the details and a footer, as HTML with the same
/// content as plain text. Mail programs ignore style sheets, so the HTML carries its styles itself.
/// </summary>
internal static class EmailBody
{
    private const string LogoResource = "email-logo.png";

    private static readonly byte[] Logo = ReadLogo();

    public static MimeEntity Create(
        string language, string greeting, string intro, IReadOnlyList<(string Label, string Value)> details,
        string? link, string linkText, string footer, params (string Name, byte[] Content, ContentType Type)[] attachments)
    {
        var text = new StringBuilder().Append(greeting).Append("\n\n").Append(intro).Append("\n\n");
        foreach (var (label, value) in details)
        {
            text.Append(label).Append(": ").Append(value).Append('\n');
        }
        if (link is not null)
        {
            text.Append('\n').Append(link).Append('\n');
        }
        text.Append('\n').Append(footer);

        var builder = new BodyBuilder { TextBody = text.ToString() };
        var logo = builder.LinkedResources.Add("work-commons.png", Logo, new ContentType("image", "png"));
        logo.ContentId = MimeUtils.GenerateMessageId();
        builder.HtmlBody = Html(language, logo.ContentId, greeting, intro, details, link, linkText, footer);
        foreach (var (name, content, type) in attachments)
        {
            builder.Attachments.Add(name, content, type);
        }
        return builder.ToMessageBody();
    }

    private static string Html(
        string language, string logoId, string greeting, string intro, IReadOnlyList<(string Label, string Value)> details,
        string? link, string linkText, string footer)
    {
        // Titles and names are typed by people, so everything is encoded.
        static string E(string value) => WebUtility.HtmlEncode(value);

        var rows = new StringBuilder();
        foreach (var (label, value) in details)
        {
            rows.Append("<tr><td style=\"padding:8px 16px 8px 0;color:#64748b;vertical-align:top;white-space:nowrap\">")
                .Append(E(label)).Append("</td><td style=\"padding:8px 0;font-weight:600\">").Append(E(value)).Append("</td></tr>");
        }
        var button = link is null ? "" :
            $"<p style=\"margin:24px 0 0\"><a href=\"{E(link)}\" style=\"background:#0066ff;color:#ffffff;text-decoration:none;"
            + $"padding:10px 18px;border-radius:6px;display:inline-block\">{E(linkText)}</a></p>";

        return $"<!DOCTYPE html><html lang=\"{E(language)}\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"></head>"
            + "<body style=\"margin:0;padding:24px 12px;background:#f1f5f9;color:#020817;font-family:Outfit,Arial,'PingFang SC','Microsoft YaHei',sans-serif;font-size:15px;line-height:1.5\">"
            + "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:520px;margin:0 auto;"
            + "background:#ffffff;border:1px solid #e2e8f0;border-radius:12px\"><tr><td style=\"padding:28px\">"
            + $"<img src=\"cid:{logoId}\" width=\"180\" alt=\"Work Commons\" style=\"display:block;border:0;margin:0 0 24px\">"
            + $"<p style=\"margin:0 0 12px\">{E(greeting)}</p><p style=\"margin:0 0 16px\">{E(intro)}</p>"
            + "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"width:100%;border-top:1px solid #e2e8f0;"
            + $"border-bottom:1px solid #e2e8f0\">{rows}</table>{button}"
            + $"<p style=\"margin:24px 0 0;color:#64748b;font-size:13px\">{E(footer)}</p>"
            + "</td></tr></table></body></html>";
    }

    private static byte[] ReadLogo()
    {
        using var stream = typeof(EmailBody).Assembly.GetManifestResourceStream(LogoResource)
            ?? throw new InvalidOperationException($"The embedded {LogoResource} is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
