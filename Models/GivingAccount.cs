using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public sealed class GivingPaymentUrlAttribute : ValidationAttribute
{
    public GivingPaymentUrlAttribute() : base("Use a secure Paystack or Flutterwave checkout URL.") { }
    public override bool IsValid(object? value)
    {
        if (value is null || string.IsNullOrWhiteSpace(value.ToString())) return true;
        if (!Uri.TryCreate(value.ToString(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)) return false;
        var host = uri.Host.ToLowerInvariant();
        return host == "paystack.com" || host.EndsWith(".paystack.com") || host == "flutterwave.com" || host.EndsWith(".flutterwave.com");
    }
}

public sealed class GivingAccount
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string AccountName { get; set; } = "";
    [Required, StringLength(100)] public string BankName { get; set; } = "";
    [Required, StringLength(10), RegularExpression(@"^\d{10}$", ErrorMessage = "Enter a 10-digit Nigerian bank account number.")]
    public string AccountNumber { get; set; } = "";
    [GivingPaymentUrl, StringLength(1000)] public string? PaymentUrl { get; set; }
    public bool IsActive { get; set; } = true;
    [Range(0, 999)] public int DisplayOrder { get; set; }
}
