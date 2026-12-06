using QRCoder;

namespace LaundrySelfService.Services;

public interface IQrCodeService
{
    /// <summary>Renders text as a PNG QR code and returns it as a data URI.</summary>
    string ToPngDataUri(string payload);
}

/// <summary>
/// Receipt QR codes are embedded straight into the HTML as a data URI, so the
/// receipt prints even when the browser is offline or the page is saved.
/// </summary>
public sealed class QrCodeService : IQrCodeService
{
    public string ToPngDataUri(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("Isi QR tidak boleh kosong.", nameof(payload));
        }

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        using var png = new PngByteQRCode(data);
        var bytes = png.GetGraphic(8);

        return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
    }
}
