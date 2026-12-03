namespace LaundrySelfService.Models;

public enum UserRole
{
    Admin,
    Cashier
}

public enum MachineType
{
    Washer,
    Dryer
}

public enum MachineStatus
{
    Available,
    InUse,
    OutOfService
}

public enum TransactionStatus
{
    Running,
    Finished,
    Cancelled
}

public enum PaymentMethod
{
    Cash,
    QRIS,
    Transfer
}

public enum MaintenanceStatus
{
    Open,
    Done
}
