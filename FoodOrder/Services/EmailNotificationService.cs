using System.Net;
using System.Net.Mail;
using FoodOrder.Models.Enums;

namespace FoodOrder.Services;

public interface IEmailNotificationService
{
    Task SendEmailAsync(string toEmail, string subject, string htmlBody);
    Task SendOrderStatusEmailAsync(string? toEmail, string customerName, string orderCode, string restaurantName, OrderStatus status, decimal totalAmount, string? extraNote = null);
    Task SendPasswordResetEmailAsync(string toEmail, string resetLink);
}

public class EmailNotificationService : IEmailNotificationService
{
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<EmailNotificationService> _logger;

    public EmailNotificationService(IConfiguration config, IWebHostEnvironment env, ILogger<EmailNotificationService> logger)
    {
        _config = config;
        _env = env;
        _logger = logger;
    }

    public async Task SendEmailAsync(string toEmail, string subject, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(toEmail)) return;

        var host = _config["EmailSettings:SmtpHost"];
        var from = _config["EmailSettings:FromAddress"] ?? "noreply@foodorder.local";
        var fromName = _config["EmailSettings:FromName"] ?? "FoodOrder Platform";

        if (!string.IsNullOrWhiteSpace(host))
        {
            try
            {
                var port = _config.GetValue<int>("EmailSettings:Port", 587);
                var enableSsl = _config.GetValue<bool>("EmailSettings:EnableSsl", true);
                var user = _config["EmailSettings:Username"];
                var pass = _config["EmailSettings:Password"];

                using var client = new SmtpClient(host, port) { EnableSsl = enableSsl };
                if (!string.IsNullOrWhiteSpace(user))
                {
                    client.Credentials = new NetworkCredential(user, pass);
                }

                using var msg = new MailMessage
                {
                    From = new MailAddress(from, fromName),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                msg.To.Add(toEmail);
                await client.SendMailAsync(msg);
                _logger.LogInformation("SMTP email sent to {Email}: {Subject}", toEmail, subject);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SMTP send failed for {Email}; falling back to local outbox.", toEmail);
            }
        }

        // Local dev / fallback outbox: save HTML email for easy inspection without crashing
        try
        {
            var outboxDir = Path.Combine(_env.ContentRootPath, "App_Data", "EmailOutbox");
            Directory.CreateDirectory(outboxDir);
            var safeRecipient = string.Concat(toEmail.Split(Path.GetInvalidFileNameChars()));
            var fileName = $"{DateTime.Now:yyyyMMdd_HHmmssfff}_{safeRecipient}.html";
            var content = $"<!-- To: {toEmail} | Subject: {subject} | Sent: {DateTime.Now:O} -->\n{htmlBody}";
            await File.WriteAllTextAsync(Path.Combine(outboxDir, fileName), content);
            _logger.LogInformation("Email saved to local outbox {File} for {Email}: {Subject}", fileName, toEmail, subject);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write local outbox email for {Email}", toEmail);
        }
    }

    public Task SendOrderStatusEmailAsync(
        string? toEmail,
        string customerName,
        string orderCode,
        string restaurantName,
        OrderStatus status,
        decimal totalAmount,
        string? extraNote = null)
    {
        if (string.IsNullOrWhiteSpace(toEmail)) return Task.CompletedTask;

        var statusLabel = status.GetDisplayName();
        var subject = $"[FoodOrder] Đơn #{orderCode} — {statusLabel}";
        var noteBlock = string.IsNullOrWhiteSpace(extraNote)
            ? string.Empty
            : $"<p style='background:#fff8eb;border-left:3px solid #f59e0b;padding:10px 14px;border-radius:8px;color:#78350f;'>{WebUtility.HtmlEncode(extraNote)}</p>";

        var html = $@"
<!DOCTYPE html>
<html lang='vi'>
<body style='font-family:Segoe UI,Arial,sans-serif;background:#f8f3ec;padding:24px;color:#231915;'>
  <div style='max-width:560px;margin:0 auto;background:#ffffff;border-radius:16px;padding:28px;border:1px solid #efe4d6;'>
    <div style='font-size:20px;font-weight:800;color:#e8281a;margin-bottom:8px;'>FoodOrder</div>
    <h2 style='margin:0 0 12px;font-size:18px;'>Cập nhật trạng thái đơn #{WebUtility.HtmlEncode(orderCode)}</h2>
    <p>Xin chào <strong>{WebUtility.HtmlEncode(customerName)}</strong>,</p>
    <p>Đơn hàng của bạn tại <strong>{WebUtility.HtmlEncode(restaurantName)}</strong> vừa chuyển sang trạng thái:
       <span style='display:inline-block;background:#fef3c7;color:#92400e;font-weight:700;padding:4px 12px;border-radius:999px;'>{WebUtility.HtmlEncode(statusLabel)}</span>
    </p>
    <p><strong>Tổng thanh toán:</strong> {totalAmount:N0} đ</p>
    {noteBlock}
    <hr style='border:0;border-top:1px solid #f0e6d8;margin:20px 0;' />
    <p style='font-size:12px;color:#8b7b6e;margin:0;'>Cảm ơn bạn đã đặt món trên FoodOrder.</p>
  </div>
</body>
</html>";

        return SendEmailAsync(toEmail, subject, html);
    }

    public Task SendPasswordResetEmailAsync(string toEmail, string resetLink)
    {
        var subject = "[FoodOrder] Yêu cầu đặt lại mật khẩu";
        var safeLink = WebUtility.HtmlEncode(resetLink);
        var html = $@"
<!DOCTYPE html>
<html lang='vi'>
<body style='font-family:Segoe UI,Arial,sans-serif;background:#f8f3ec;padding:24px;color:#231915;'>
  <div style='max-width:560px;margin:0 auto;background:#ffffff;border-radius:16px;padding:28px;border:1px solid #efe4d6;'>
    <div style='font-size:20px;font-weight:800;color:#e8281a;margin-bottom:8px;'>FoodOrder</div>
    <h2 style='margin:0 0 12px;font-size:18px;'>Đặt lại mật khẩu tài khoản</h2>
    <p>Bạn vừa yêu cầu đặt lại mật khẩu cho tài khoản <strong>{WebUtility.HtmlEncode(toEmail)}</strong>.</p>
    <p style='margin:20px 0;'>
      <a href='{safeLink}' style='display:inline-block;background:#e8281a;color:#ffffff;text-decoration:none;font-weight:700;padding:12px 24px;border-radius:999px;'>Đặt lại mật khẩu ngay</a>
    </p>
    <p style='font-size:12px;color:#8b7b6e;'>Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email này.</p>
  </div>
</body>
</html>";

        return SendEmailAsync(toEmail, subject, html);
    }
}
