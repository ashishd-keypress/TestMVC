using System.Data;
using System.Net;
using System.Net.Mail;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TestMVC.Interface;

namespace Utility
{
    public class EmailSender : IEmailSender
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(IConfiguration configuration, ILogger<EmailSender> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<EmailSendResult> SendVerificationOtpAsync(int? userId, string recipientEmail, string otpCode, int expiryMinutes)
        {
            string subject = $"Your Verification OTP: {otpCode}";
            string htmlBody = $@"
                <div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 540px; margin: 0 auto; padding: 24px; border: 1px solid #e2e8f0; border-radius: 12px; background: #ffffff;"">
                    <h2 style=""color: #4f46e5; margin-top: 0; margin-bottom: 10px;"">Email Address Verification</h2>
                    <p style=""color: #334155; font-size: 14px; line-height: 1.5;"">Use the one-time verification code below to verify your registered email address:</p>
                    <div style=""font-size: 30px; font-weight: 800; letter-spacing: 6px; padding: 16px 20px; background: #eef2ff; color: #312e81; border: 1px solid #c7d2fe; border-radius: 10px; text-align: center; margin: 20px 0;"">
                        {WebUtility.HtmlEncode(otpCode)}
                    </div>
                    <p style=""color: #64748b; font-size: 13px; margin-bottom: 0;"">This OTP expires in <strong>{expiryMinutes} minutes</strong>. If you did not request this verification, you can safely ignore this message.</p>
                </div>";

            return await SendEmailAsync(userId, recipientEmail, subject, htmlBody);
        }

        public async Task<EmailSendResult> SendEmailAsync(
            int? userId,
            string recipientEmail,
            string subject,
            string htmlBody,
            SmtpConfigOptions? overrideConfig = null)
        {
            string cleanRecipient = (recipientEmail ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanRecipient))
            {
                return new EmailSendResult
                {
                    Sent = false,
                    DeliveryMode = "validation-error",
                    ErrorMessage = "Recipient email address is required."
                };
            }

            SmtpConfigOptions cfg = overrideConfig ?? await ResolveSmtpConfigAsync(userId);
            string host = (cfg.SmtpHost ?? string.Empty).Trim();
            string username = (cfg.Username ?? string.Empty).Trim();
            string password = cfg.Password ?? string.Empty;
            string senderEmail = (cfg.SenderEmail ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(senderEmail) && username.Contains('@'))
            {
                senderEmail = username;
            }
            string senderName = string.IsNullOrWhiteSpace(cfg.SenderName) ? "TestMVC Store Manager" : cfg.SenderName.Trim();
            int port = cfg.SmtpPort > 0 && cfg.SmtpPort <= 65535 ? cfg.SmtpPort : 587;
            bool enableSsl = cfg.EnableSsl;

            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(senderEmail))
            {
                string configMsg = "SMTP email server is not configured. Please enter your SMTP Host, Sender Email, Username, and App Password in Settings -> Email & SMTP Setup (or appsettings.json).";
                LogEmailEvent("EmailErrors", "errors", $"[NOT_CONFIGURED] To={cleanRecipient} | UserId={userId} | Reason={configMsg}");
                _logger.LogWarning("Email delivery skipped for {Recipient}: {Reason}", cleanRecipient, configMsg);
                return new EmailSendResult
                {
                    Sent = false,
                    DeliveryMode = "not-configured",
                    IsConfigurationMissing = true,
                    ErrorMessage = configMsg
                };
            }

            try
            {
                using var message = new MailMessage
                {
                    From = new MailAddress(senderEmail, senderName),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                message.To.Add(new MailAddress(cleanRecipient));

                using var client = new SmtpClient(host, port)
                {
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false,
                    EnableSsl = enableSsl,
                    Timeout = 15000
                };

                if (!string.IsNullOrWhiteSpace(username))
                {
                    client.Credentials = new NetworkCredential(username, password);
                }

                await client.SendMailAsync(message);

                LogEmailEvent("EmailDelivery", "sent", $"[SENT] Host={host}:{port} | SSL={enableSsl} | From={senderEmail} | To={cleanRecipient} | Subject={subject}");
                _logger.LogInformation("Email sent cleanly via {Host}:{Port} to {Recipient}", host, port, cleanRecipient);

                return new EmailSendResult { Sent = true, DeliveryMode = "smtp" };
            }
            catch (SmtpException smtpEx)
            {
                string friendlyError = FormatSmtpError(smtpEx, host, port);
                LogEmailEvent("EmailErrors", "errors",
                    $"[SMTP_ERROR] Host={host}:{port} | SSL={enableSsl} | From={senderEmail} | User={username} | To={cleanRecipient} | Status={smtpEx.StatusCode} | Error={smtpEx.Message} | Inner={smtpEx.InnerException?.Message}");
                _logger.LogError(smtpEx, "SMTP error sending to {Recipient} via {Host}:{Port}", cleanRecipient, host, port);

                return new EmailSendResult
                {
                    Sent = false,
                    DeliveryMode = "smtp-error",
                    ErrorMessage = friendlyError
                };
            }
            catch (Exception ex)
            {
                string errMsg = $"Failed to send email via {host}:{port}: {ex.Message}";
                LogEmailEvent("EmailErrors", "errors",
                    $"[EMAIL_EXCEPTION] Host={host}:{port} | To={cleanRecipient} | Error={ex}");
                _logger.LogError(ex, "Unexpected error sending email to {Recipient}", cleanRecipient);

                return new EmailSendResult
                {
                    Sent = false,
                    DeliveryMode = "smtp-error",
                    ErrorMessage = errMsg
                };
            }
        }

        private async Task<SmtpConfigOptions> ResolveSmtpConfigAsync(int? userId)
        {
            var cfg = new SmtpConfigOptions();

            if (userId.HasValue && userId.Value > 0)
            {
                string? rawConn = _configuration.GetConnectionString("DefaultConnection");
                if (!string.IsNullOrWhiteSpace(rawConn))
                {
                    try
                    {
                        using var conn = new SqlConnection(rawConn);
                        await conn.OpenAsync();
                        using var cmd = new SqlCommand("dbo.sp_GetUserSmtpSettings", conn);
                        cmd.CommandType = CommandType.StoredProcedure;
                        cmd.Parameters.AddWithValue("@UserId", userId.Value);

                        using var reader = await cmd.ExecuteReaderAsync();
                        if (await reader.ReadAsync())
                        {
                            cfg.SmtpHost = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                            cfg.SmtpPort = reader.IsDBNull(1) ? 587 : reader.GetInt32(1);
                            cfg.EnableSsl = !reader.IsDBNull(2) && reader.GetBoolean(2);
                            cfg.SenderName = reader.IsDBNull(3) ? "TestMVC Store Manager" : reader.GetString(3);
                            cfg.SenderEmail = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
                            cfg.Username = reader.IsDBNull(5) ? string.Empty : reader.GetString(5);
                            cfg.Password = reader.IsDBNull(6) ? string.Empty : reader.GetString(6);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not load per-user SMTP settings for UserId={UserId}; falling back to appsettings.json.", userId);
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(cfg.SmtpHost))
            {
                cfg.SmtpHost = _configuration["EmailSettings:SmtpHost"] ?? string.Empty;
                cfg.SmtpPort = int.TryParse(_configuration["EmailSettings:SmtpPort"], out int p) ? p : 587;
                cfg.EnableSsl = !bool.TryParse(_configuration["EmailSettings:EnableSsl"], out bool ssl) || ssl;
                cfg.SenderName = _configuration["EmailSettings:SenderName"] ?? "TestMVC Store Manager";
                cfg.SenderEmail = _configuration["EmailSettings:SenderEmail"] ?? string.Empty;
                cfg.Username = _configuration["EmailSettings:Username"] ?? string.Empty;
                cfg.Password = _configuration["EmailSettings:Password"] ?? string.Empty;
            }

            return cfg;
        }

        private static string FormatSmtpError(SmtpException ex, string host, int port)
        {
            string full = (ex.Message + " " + ex.InnerException?.Message).Trim();
            if (full.Contains("5.7.8", StringComparison.OrdinalIgnoreCase) ||
                full.Contains("Authentication", StringComparison.OrdinalIgnoreCase) ||
                full.Contains("535", StringComparison.OrdinalIgnoreCase))
            {
                return $"SMTP authentication failed at {host}:{port}. If using Gmail, turn on 2-Step Verification and enter a 16-character Gmail App Password in Settings -> Email & SMTP Setup.";
            }

            if (full.Contains("STARTTLS", StringComparison.OrdinalIgnoreCase) || full.Contains("5.7.0", StringComparison.OrdinalIgnoreCase))
            {
                return $"SMTP server {host}:{port} requires SSL/TLS encryption. Please enable SSL/STARTTLS in Email & SMTP Setup.";
            }

            if (ex.StatusCode == SmtpStatusCode.GeneralFailure || full.Contains("Unable to connect", StringComparison.OrdinalIgnoreCase))
            {
                return $"Could not connect to SMTP server {host}:{port}. Check host, port (usually 587), and network/firewall access. Details: {ex.Message}";
            }

            return $"SMTP delivery failed ({host}:{port} / {ex.StatusCode}): {ex.Message}";
        }

        private static void LogEmailEvent(string category, string fileName, string details)
        {
            string line = $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} UTC | {details}{Environment.NewLine}";
            string folder = Path.Combine(category, DateTime.UtcNow.ToString("yyyyMMdd"));
            Helper.WriteToFile(line, folder, fileName, false);
        }
    }
}
