namespace TestMVC.Interface
{
    public sealed class SmtpConfigOptions
    {
        public string SmtpHost { get; set; } = string.Empty;
        public int SmtpPort { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string SenderName { get; set; } = "TestMVC Store Manager";
        public string SenderEmail { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public sealed class EmailSendResult
    {
        public bool Sent { get; init; }
        public string DeliveryMode { get; init; } = "smtp";
        public bool IsConfigurationMissing { get; init; }
        public string? ErrorMessage { get; init; }
    }

    public interface IEmailSender
    {
        Task<EmailSendResult> SendEmailAsync(int? userId, string recipientEmail, string subject, string htmlBody, SmtpConfigOptions? overrideConfig = null);
        Task<EmailSendResult> SendVerificationOtpAsync(int? userId, string recipientEmail, string otpCode, int expiryMinutes);
    }
}
