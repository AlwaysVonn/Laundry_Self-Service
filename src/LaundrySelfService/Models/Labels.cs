using System.Globalization;

namespace LaundrySelfService.Models;

/// <summary>Indonesian labels and display formatting shared by views and API DTOs.</summary>
public static class Labels
{
    private static readonly CultureInfo Id = ResolveCulture();

    private static CultureInfo ResolveCulture()
    {
        try
        {
            return CultureInfo.GetCultureInfo("id-ID");
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    public static string MachineTypeLabel(MachineType value) => value switch
    {
        MachineType.Washer => "Mesin Cuci",
        MachineType.Dryer => "Pengering",
        _ => value.ToString()
    };

    public static string MachineStatusLabel(MachineStatus value) => value switch
    {
        MachineStatus.Available => "Tersedia",
        MachineStatus.InUse => "Dipakai",
        MachineStatus.OutOfService => "Perbaikan",
        _ => value.ToString()
    };

    public static string TransactionStatusLabel(TransactionStatus value) => value switch
    {
        TransactionStatus.Running => "Berjalan",
        TransactionStatus.Finished => "Selesai",
        TransactionStatus.Cancelled => "Dibatalkan",
        _ => value.ToString()
    };

    public static string PaymentMethodLabel(PaymentMethod value) => value switch
    {
        PaymentMethod.Cash => "Tunai",
        PaymentMethod.QRIS => "QRIS",
        PaymentMethod.Transfer => "Transfer",
        _ => value.ToString()
    };

    public static string MaintenanceStatusLabel(MaintenanceStatus value) => value switch
    {
        MaintenanceStatus.Open => "Dalam Perbaikan",
        MaintenanceStatus.Done => "Selesai",
        _ => value.ToString()
    };

    public static string UserRoleLabel(UserRole value) => value switch
    {
        UserRole.Admin => "Administrator",
        UserRole.Cashier => "Kasir",
        _ => value.ToString()
    };

    public static string MachineStatusClass(MachineStatus value) => value switch
    {
        MachineStatus.Available => "badge-soft-success",
        MachineStatus.InUse => "badge-soft-warning",
        _ => "badge-soft-danger"
    };

    public static string TransactionStatusClass(TransactionStatus value) => value switch
    {
        TransactionStatus.Running => "badge-soft-warning",
        TransactionStatus.Finished => "badge-soft-success",
        _ => "badge-soft-danger"
    };

    public static string MaintenanceStatusClass(MaintenanceStatus value) => value switch
    {
        MaintenanceStatus.Open => "badge-soft-warning",
        _ => "badge-soft-success"
    };

    public static string Rupiah(decimal value) => "Rp " + value.ToString("N0", Id);

    public static string Date(DateTime value) => value.ToString("dd MMM yyyy", Id);

    public static string Date(DateOnly value) => value.ToString("dd MMM yyyy", Id);

    public static string DateTimeValue(DateTime value) => value.ToString("dd MMM yyyy HH:mm", Id);

    public static string Time(DateTime value) => value.ToString("HH:mm", Id);

    public static string Duration(int minutes)
    {
        if (minutes < 60)
        {
            return $"{minutes} mnt";
        }

        var hours = minutes / 60;
        var remainder = minutes % 60;
        return remainder == 0 ? $"{hours} jam" : $"{hours} jam {remainder} mnt";
    }
}
