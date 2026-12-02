namespace ShipFlow.Application.Common.Interfaces;

public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default);
}

public interface ISmsSender
{
    Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}

public interface IWhatsAppSender
{
    Task SendAsync(string phoneNumber, string templateName, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default);
}

public interface IPushNotificationSender
{
    Task SendAsync(Guid userId, string title, string body, IReadOnlyDictionary<string, string>? data = null, CancellationToken cancellationToken = default);
}

public sealed record PaymentCheckoutRequest(Guid CompanyId, decimal Amount, string Currency, string ReferenceId, string Description);
public sealed record PaymentCheckoutResult(string GatewayReference, string CheckoutUrl);

public interface IPaymentGateway
{
    Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken = default);
}

public interface IBarcodeGenerator
{
    byte[] GenerateSvg(string content);
}

public interface IPdfGenerator
{
    byte[] GenerateFromHtml(string htmlContent);
}

public interface IFileStorage
{
    Task<string> SaveAsync(string relativeFolder, string fileName, Stream content, string contentType, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);
}

public interface IMapsService
{
    string BuildNavigationDeepLink(decimal? latitude, decimal? longitude, string fallbackAddress);
}
