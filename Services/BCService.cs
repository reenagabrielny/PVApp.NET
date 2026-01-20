using System.Net;
using System.Net.Http.Json;
using PVApp.NET.Models;

namespace PVApp.NET.Services;

public class BCService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public BCService(IConfiguration config)
    {
        _config = config;
        
        var bcConfig = _config.GetSection("BusinessCentral");
        
        // NOTE: For Linux compatibility, ensure the following packages are installed on the server:
        // - gss-ntlmssp
        // - libgssapi-krb5-2 (or equivalent)
        // .NET Core uses the system's GSSAPI for NTLM authentication on Linux.
        var handler = new HttpClientHandler
        {
            Credentials = new NetworkCredential(
                bcConfig["Username"],
                bcConfig["Password"],
                bcConfig["Domain"]
            )
        };
        
        _httpClient = new HttpClient(handler);
    }

    public async Task<BCItem?> FetchBCItemAsync(string number)
    {
        var baseUrl = _config["BusinessCentral:BaseUrl"];
        var url = $"{baseUrl}?$filter=number eq '{number}'";
        
        try
        {
            var response = await _httpClient.GetFromJsonAsync<BCResponse>(url);
            return response?.Value?.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"BC API Error: {ex.Message}");
            throw;
        }
    }

    public async Task<object?> FetchItemCustomAttributesAsync(string itemNo)
    {
        var customUrl = _config["BusinessCentral:CustomUrl"];
        // URL encode the itemNo to be safe, though OData often uses single quotes
        var url = $"{customUrl}?$filter=itemNo eq '{itemNo}'";
        
        try
        {
            // Using object/dynamic for flexibility as we don't have the schema for this custom endpoint
            return await _httpClient.GetFromJsonAsync<object>(url);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"BC Custom API Error: {ex.Message}");
            throw;
        }
    }
}
