using System.Net;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class CustomerTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Customers_get_sequential_codes_and_are_searchable_by_name_phone_and_cnic()
    {
        var (client, _) = await api.RegisterTenantAsync();
        var a = await TenantWorldExtensions.Read<CustomerDto>(await client.PostAsJsonAsync("/api/customers",
            new SaveCustomerRequest("Rana Tariq", FatherName: "Rana Bashir", Cnic: "35202-1234567-1", Phone: "0300 1234567")));
        var b = await TenantWorldExtensions.Read<CustomerDto>(await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Haji Nawaz")));

        Assert.Equal("C-0001", a.Code);
        Assert.Equal("C-0002", b.Code);
        Assert.Equal("3520212345671", a.Cnic);

        async Task<string[]> Search(string q) =>
            (await client.GetFromJsonAsync<PagedResult<CustomerDto>>($"/api/customers?search={Uri.EscapeDataString(q)}", Json.Options))!
            .Items.Select(c => c.Name).ToArray();
        Assert.Equal(["Rana Tariq"], await Search("tariq"));
        Assert.Equal(["Rana Tariq"], await Search("1234567"));
        Assert.Equal(["Haji Nawaz"], await Search("C-0002"));
    }

    [Fact]
    public async Task Duplicate_cnic_is_rejected_and_bad_cnic_is_invalid()
    {
        var (client, _) = await api.RegisterTenantAsync();
        await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("One", Cnic: "3520212345672"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Two", Cnic: "35202-1234567-2"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Bad", Cnic: "12345"))).StatusCode);
    }
}
