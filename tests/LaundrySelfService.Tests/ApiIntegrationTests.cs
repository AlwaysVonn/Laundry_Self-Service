using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LaundrySelfService.Tests;

public class ApiIntegrationTests
{
    private sealed record TransactionScenario(
        int TransactionId,
        string Code,
        int MachineId,
        int ProductId,
        int StockBefore,
        decimal ExpectedTotal);

    private static HttpClient Client(TestWebAppFactory factory, string? user = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        if (user is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
        }

        return client;
    }

    [Fact]
    public async Task Anonymous_api_request_gets_401_problem_json()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = Client(factory);

        var response = await client.GetAsync("/api/v1/machines");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Tidak terautentikasi", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Cashier_is_forbidden_from_admin_endpoints()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = Client(factory, "kasir");

        var response = await client.GetAsync("/api/v1/machines");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Akses ditolak", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Admin_can_create_machine_and_gets_location()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = Client(factory, "admin");

        var response = await client.PostAsJsonAsync("/api/v1/machines", new
        {
            code = "w-99",
            type = "Washer",
            capacityKg = 9.5m
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var machine = await response.Content.ReadFromJsonAsync<MachineDto>();
        Assert.NotNull(machine);
        Assert.Equal("W-99", machine!.Code);
        Assert.Equal("Washer", machine.Type);
        Assert.Equal("Available", machine.Status);
        Assert.Equal(9.5m, machine.CapacityKg);
    }

    [Fact]
    public async Task Create_machine_with_invalid_data_returns_validation_problem()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = Client(factory, "admin");

        var response = await client.PostAsJsonAsync("/api/v1/machines", new
        {
            code = "",
            type = "Washer",
            capacityKg = 0m
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Kode mesin wajib diisi.", body);
        Assert.Contains("Kapasitas harus lebih dari 0 kg.", body);
    }

    [Fact]
    public async Task Availability_is_public_and_lists_seeded_machines()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = Client(factory);

        var response = await client.GetAsync("/api/v1/availability");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var availability = await response.Content.ReadFromJsonAsync<AvailabilityDto>();
        Assert.NotNull(availability);
        Assert.Equal(6, availability!.Machines.Count);
        Assert.Equal(6, availability.AvailableCount);
        Assert.Equal(0, availability.InUseCount);
    }

    [Fact]
    public async Task Transaction_create_deducts_stock_and_marks_machine_in_use()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var admin = Client(factory, "admin");
        var cashier = Client(factory, "kasir");

        var scenario = await CreateTransactionAsync(cashier, admin);

        var product = await admin.GetFromJsonAsync<ProductDto>($"/api/v1/products/{scenario.ProductId}");
        Assert.NotNull(product);
        Assert.Equal(scenario.StockBefore - 2, product!.StockQty);

        var machine = await admin.GetFromJsonAsync<MachineDto>($"/api/v1/machines/{scenario.MachineId}");
        Assert.NotNull(machine);
        Assert.Equal("InUse", machine!.Status);
    }

    [Fact]
    public async Task Delete_machine_with_transaction_history_returns_409()
    {
        using var factory = new TestWebAppFactory();
        await factory.InitializeDatabaseAsync();
        var admin = Client(factory, "admin");
        var cashier = Client(factory, "kasir");

        var scenario = await CreateTransactionAsync(cashier, admin);

        var response = await admin.DeleteAsync($"/api/v1/machines/{scenario.MachineId}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("tidak dapat dihapus", body);
    }

    private static async Task<TransactionScenario> CreateTransactionAsync(
        HttpClient cashier,
        HttpClient admin)
    {
        var machines = await admin.GetFromJsonAsync<PagedResponse<MachineDto>>(
            "/api/v1/machines?pageSize=100");
        Assert.NotNull(machines);
        var machine = machines!.Items.First(m => m.Type == "Washer" && m.Status == "Available");

        var services = await admin.GetFromJsonAsync<PagedResponse<ServiceDto>>(
            "/api/v1/services?pageSize=100");
        Assert.NotNull(services);
        var service = services!.Items.First(s => s.MachineType == "Washer");

        var customers = await admin.GetFromJsonAsync<PagedResponse<CustomerDto>>(
            "/api/v1/customers?pageSize=100");
        Assert.NotNull(customers);
        var customer = customers!.Items[0];

        var products = await admin.GetFromJsonAsync<PagedResponse<ProductDto>>(
            "/api/v1/products?pageSize=100");
        Assert.NotNull(products);
        var product = products!.Items.First(p => p.StockQty >= 2);

        var response = await cashier.PostAsJsonAsync("/api/v1/transactions", new
        {
            customerId = customer.Id,
            machineId = machine.Id,
            serviceId = service.Id,
            items = new[] { new { productId = product.Id, quantity = 2 } },
            payment = new { method = "Cash", amount = 50000m }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<TransactionCreatedDto>();
        Assert.NotNull(created);
        Assert.StartsWith("TRX-", created!.Code);

        var expectedTotal = service.Price + product.UnitPrice * 2;
        Assert.Equal(expectedTotal, created.Total);

        return new TransactionScenario(
            created.Id,
            created.Code,
            machine.Id,
            product.Id,
            product.StockQty,
            expectedTotal);
    }
}
