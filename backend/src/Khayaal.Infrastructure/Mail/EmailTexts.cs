using System.Net;

namespace Khayaal.Infrastructure.Mail;

/// <summary>The emails people receive, in the language they use the app in.</summary>
public static class EmailTexts
{
    public static Email ResetPassword(string to, string name, string language, string link) => language == "ar"
        ? Build(to, "ar", "إعادة تعيين كلمة المرور في خيال", $"مرحبا {name}،", "وصلنا طلب لإعادة تعيين كلمة المرور الخاصة بك.", "تعيين كلمة مرور جديدة", link,
            "الرابط صالح لمدة ساعتين ويعمل مرة واحدة. إذا لم تطلب ذلك، تجاهل هذه الرسالة ولن يتغير شيء.")
        : Build(to, "en", "Reset your Khayaal password", $"Hello {name},", "We received a request to reset your password.", "Choose a new password", link,
            "The link works once, for 2 hours. If you did not ask for this, ignore this email and nothing will change.");

    public static Email ConfirmAddress(string to, string name, string language, string link) => language == "ar"
        ? Build(to, "ar", "تأكيد بريدك الإلكتروني في خيال", $"مرحبا {name}،", $"أكد أنك تريد استخدام {to} لحسابك في خيال.", "تأكيد البريد الإلكتروني", link,
            "الرابط صالح لمدة ساعتين. إذا لم تطلب ذلك، تجاهل هذه الرسالة.")
        : Build(to, "en", "Confirm your email for Khayaal", $"Hello {name},", $"Confirm that you want to use {to} for your Khayaal account.", "Confirm email", link,
            "The link works for 2 hours. If you did not ask for this, ignore this email.");

    /// <summary>Goes to the old address, so its owner notices if someone else is behind the change.</summary>
    public static Email AddressChanging(string to, string name, string language) => language == "ar"
        ? Build(to, "ar", "طلب تغيير بريدك الإلكتروني في خيال", $"مرحبا {name}،", "طلب شخص ما تغيير البريد الإلكتروني لحسابك في خيال. سيبقى هذا البريد مستخدما حتى يتم تأكيد البريد الجديد.", null, null,
            "إذا لم تكن أنت من طلب ذلك، غير كلمة المرور الآن وأخبر المالك.")
        : Build(to, "en", "Your Khayaal email is being changed", $"Hello {name},", "Someone asked to change the email of your Khayaal account. This address stays in use until the new one is confirmed.", null, null,
            "If this was not you, change your password now and tell the owner.");

    private static Email Build(string to, string lang, string subject, string hello, string text, string? action, string? link, string note)
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        var (dir, side) = lang == "ar" ? ("rtl", "right") : ("ltr", "left");
        var button = link is null ? "" : $"""
            <p style="margin:0 0 24px"><a href="{E(link)}" style="display:inline-block;padding:12px 24px;border-radius:10px;background:#eb5668;color:#17181f;font-weight:700;text-decoration:none">{E(action!)}</a></p>
            """;
        var plainLink = link is null ? "" : $"""<p dir="ltr" style="margin:16px 0 0;font-size:12px;color:#62646f;word-break:break-all;text-align:{side}">{E(link)}</p>""";
        var html = $"""
            <!doctype html>
            <html lang="{lang}" dir="{dir}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>{E(subject)}</title></head>
            <body style="margin:0;padding:24px 12px;background:#f6f3f1;font-family:'Segoe UI',Tahoma,Arial,sans-serif;color:#1f2029">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:520px;margin:0 auto;background:#ffffff;border-radius:16px;overflow:hidden">
            <tr><td style="padding:20px 28px;background:#eb5668;color:#17181f;font-size:22px;font-weight:700;text-align:{side}">Khayaal</td></tr>
            <tr><td style="padding:28px;font-size:16px;line-height:1.6;text-align:{side}">
            <p style="margin:0 0 12px;font-weight:700">{E(hello)}</p><p style="margin:0 0 24px">{E(text)}</p>
            {button}<p style="margin:0;font-size:14px;color:#62646f">{E(note)}</p>{plainLink}
            </td></tr></table></body></html>
            """;
        return new(to, subject, html, string.Join("\n\n", new[] { hello, text, link is null ? null : $"{action}:\n{link}", note }.Where(p => p is not null)));
    }
}
