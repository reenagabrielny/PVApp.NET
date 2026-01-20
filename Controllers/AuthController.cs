using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PVApp.NET.Data;

namespace PVApp.NET.Controllers;

[ApiController]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly AppDbContext _db;
    private readonly HttpClient _httpClient;

    public AuthController(IConfiguration config, AppDbContext db, HttpClient httpClient)
    {
        _config = config;
        _db = db;
        _httpClient = httpClient;
    }

    [HttpGet("/")]
    public IActionResult Index()
    {
        return RedirectToAction("Auth");
    }

    [HttpGet("auth")]
    public IActionResult Auth()
    {
        var shop = _config["Shopify:Shop"];
        var host = _config["Shopify:Host"];
        var apiKey = _config["Shopify:ApiKey"];
        
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        
        var url = $"https://{shop}/admin/oauth/authorize" +
                  $"?client_id={apiKey}" +
                  "&scope=read_products,write_products" +
                  $"&redirect_uri={host}/auth/callback" +
                  $"&state={state}";

        // Return HTML with JS to break out of iframe if necessary
        var html = $@"
            <!DOCTYPE html>
            <html>
            <head><title>Redirecting...</title></head>
            <body>
                <script>
                    if (window.top) {{
                        window.top.location.href = '{url}';
                    }} else {{
                        window.location.href = '{url}';
                    }}
                </script>
                <p>Redirecting to Shopify Auth...</p>
                <p>If you are not redirected, <a href='{url}' target='_top'>click here</a>.</p>
            </body>
            </html>";

        return Content(html, "text/html");
    }

    [HttpGet("auth/callback")]
    public async Task<IActionResult> Callback([FromQuery] string code)
    {
        var shop = _config["Shopify:Shop"];
        var apiKey = _config["Shopify:ApiKey"];
        var apiSecret = _config["Shopify:ApiSecret"];

        var url = $"https://{shop}/admin/oauth/access_token";
        
        var payload = new
        {
            client_id = apiKey,
            client_secret = apiSecret,
            code
        };

        var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(url, content);
        
        if (!response.IsSuccessStatusCode)
        {
            return StatusCode(500, "OAuth failed");
        }

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (json.TryGetProperty("access_token", out var accessTokenProp))
        {
            var token = accessTokenProp.GetString();
            if (!string.IsNullOrEmpty(token) && !string.IsNullOrEmpty(shop))
            {
                var existing = await _db.Tokens.FindAsync(shop);
                if (existing != null)
                {
                    existing.AccessToken = token;
                }
                else
                {
                    _db.Tokens.Add(new ShopToken { Shop = shop, AccessToken = token });
                }
                await _db.SaveChangesAsync();
                
                return Ok("OAuth success. App is ready.");
            }
        }

        return StatusCode(500, "OAuth failed: No access token");
    }
}
