using LaundrySelfService.Data;
using LaundrySelfService.Models;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

/// <summary>Machine lifecycle helpers shared by the dashboard, history and maintenance pages.</summary>
public class MachineService(TransactionService transactions, AppDbContext db)
{
    public Task FinishAsync(int transactionId, CancellationToken ct) =>
        transactions.FinishAsync(transactionId, ct);

    /// <summary>
    /// Opens a maintenance log for an available machine and puts it out of service.
    /// Machines that are currently in use must be finished or cancelled first.
    /// </summary>
    public async Task<MaintenanceLog> OpenMaintenanceAsync(
        int machineId,
        DateOnly maintenanceDate,
        string description,
        decimal cost,
        CancellationToken ct)
    {
        var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == machineId, ct)
            ?? throw new BusinessRuleException("Mesin tidak ditemukan.");

        if (machine.Status == MachineStatus.InUse)
        {
            throw new BusinessRuleException("Mesin sedang dipakai. Selesaikan atau batalkan transaksi terlebih dahulu.");
        }

        if (machine.Status != MachineStatus.Available)
        {
            throw new BusinessRuleException("Log maintenance baru hanya dapat dibuka untuk mesin yang tersedia.");
        }

        var log = new MaintenanceLog
        {
            MachineId = machine.MachineId,
            MaintenanceDate = maintenanceDate,
            Description = description,
            Cost = cost,
            Status = MaintenanceStatus.Open
        };

        db.MaintenanceLogs.Add(log);
        machine.Status = MachineStatus.OutOfService;
        await db.SaveChangesAsync(ct);

        return log;
    }

    /// <summary>Closes the given open maintenance log and releases the machine when nothing else holds it.</summary>
    public async Task CloseMaintenanceAsync(int logId, CancellationToken ct)
    {
        var log = await db.MaintenanceLogs.FirstOrDefaultAsync(l => l.LogId == logId, ct)
            ?? throw new BusinessRuleException("Log maintenance tidak ditemukan.");

        if (log.Status == MaintenanceStatus.Done)
        {
            throw new BusinessRuleException("Log maintenance sudah ditutup.");
        }

        log.Status = MaintenanceStatus.Done;
        await SaveAndSyncMachineAsync(log.MachineId, ct);
    }

    /// <summary>Updates a log. Reopening or closing a log keeps the machine status in sync.</summary>
    public async Task UpdateMaintenanceAsync(
        int logId,
        DateOnly maintenanceDate,
        string description,
        decimal cost,
        MaintenanceStatus status,
        CancellationToken ct)
    {
        var log = await db.MaintenanceLogs.FirstOrDefaultAsync(l => l.LogId == logId, ct)
            ?? throw new BusinessRuleException("Log maintenance tidak ditemukan.");

        var wasOpen = log.Status == MaintenanceStatus.Open;

        if (status == MaintenanceStatus.Open && !wasOpen)
        {
            var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == log.MachineId, ct)
                ?? throw new BusinessRuleException("Mesin tidak ditemukan.");

            if (machine.Status == MachineStatus.InUse)
            {
                throw new BusinessRuleException("Mesin sedang dipakai dan tidak dapat dibuka untuk maintenance.");
            }

            if (await db.MaintenanceLogs.AnyAsync(
                    l => l.MachineId == log.MachineId && l.LogId != logId && l.Status == MaintenanceStatus.Open, ct))
            {
                throw new BusinessRuleException("Sudah ada log maintenance terbuka untuk mesin ini.");
            }
        }

        log.MaintenanceDate = maintenanceDate;
        log.Description = description;
        log.Cost = cost;
        log.Status = status;

        if (wasOpen || status == MaintenanceStatus.Open)
        {
            await SaveAndSyncMachineAsync(log.MachineId, ct);
        }
        else
        {
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Deletes a log and releases the machine when the deleted log was the last open hold.</summary>
    public async Task DeleteMaintenanceAsync(int logId, CancellationToken ct)
    {
        var log = await db.MaintenanceLogs.FirstOrDefaultAsync(l => l.LogId == logId, ct)
            ?? throw new BusinessRuleException("Log maintenance tidak ditemukan.");

        var wasOpen = log.Status == MaintenanceStatus.Open;
        var machineId = log.MachineId;

        db.MaintenanceLogs.Remove(log);
        await db.SaveChangesAsync(ct);

        if (wasOpen)
        {
            await SyncMachineAsync(machineId, ct);
        }
    }

    private async Task SaveAndSyncMachineAsync(int machineId, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        await SyncMachineAsync(machineId, ct);
    }

    /// <summary>
    /// Machine is out of service while any open log exists and returns to available once the last one closes.
    /// Machines that are in use are never touched.
    /// </summary>
    private async Task SyncMachineAsync(int machineId, CancellationToken ct)
    {
        var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == machineId, ct);
        if (machine is null || machine.Status == MachineStatus.InUse)
        {
            return;
        }

        var hasOpen = await db.MaintenanceLogs.AnyAsync(
            l => l.MachineId == machineId && l.Status == MaintenanceStatus.Open, ct);

        var desired = hasOpen ? MachineStatus.OutOfService : MachineStatus.Available;
        if (machine.Status == desired)
        {
            return;
        }

        machine.Status = desired;
        await db.SaveChangesAsync(ct);
    }
}
