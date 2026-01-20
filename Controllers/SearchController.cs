using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PVApp.NET.Data;
using PVApp.NET.Services;

namespace PVApp.NET.Controllers;

[ApiController]
public class SearchController : ControllerBase
{
    private readonly BCService _bcService;
    private readonly ShopifyService _shopifyService;
    private readonly ImageService _imageService;
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public SearchController(
        BCService bcService,
        ShopifyService shopifyService,
        ImageService imageService,
        AppDbContext db,
        IConfiguration config)
    {
        _bcService = bcService;
        _shopifyService = shopifyService;
        _imageService = imageService;
        _db = db;
        _config = config;
    }

    [HttpGet("apps/item-search/api")]
    public async Task<IActionResult> Search([FromQuery] string number)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            return BadRequest(new { error = "Missing product number" });
        }
        
        try
        {
            var product = await FindOrCreateProduct(number.Trim());
            
            if (product == null)
            {
                return Ok(new { redirectUrl = $"/search?q={Uri.EscapeDataString(number)}" });
            }

            var shop = _config["Shopify:Shop"];
            return Ok(new { redirectUrl = $"https://{shop}/products/{product}" });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"API ERROR: {ex}");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    // Dev endpoint
    [HttpGet("test-search")]
    public async Task<IActionResult> TestSearch([FromQuery] string number)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            return BadRequest("Missing product number");
        }

        try
        {
            var product = await FindOrCreateProduct(number.Trim());
            if (product == null)
            {
                return Redirect($"/search?q={Uri.EscapeDataString(number)}");
            }
            
            return Ok(new { handle = product });
        }
        catch (Exception ex)
        {
             return StatusCode(500, ex.Message);
        }
    }

    [HttpGet("FetchItemFromBC")]
    public async Task<IActionResult> FetchItemFromBC([FromQuery] string itemNo)
    {
        if (string.IsNullOrWhiteSpace(itemNo))
        {
            return BadRequest(new { error = "Missing itemNo parameter" });
        }

        try
        {
            // Simple OData sanitization
            var safeItemNo = itemNo.Replace("'", "''");
            var result = await _bcService.FetchItemCustomAttributesAsync(safeItemNo);
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    private async Task<string?> FindOrCreateProduct(string number)
    {
        var shop = _config["Shopify:Shop"];
        if (string.IsNullOrEmpty(shop))
        {
            throw new Exception("Configuration 'Shopify:Shop' is missing");
        }

        var tokenEntry = await _db.Tokens.FindAsync(shop);
        
        if (tokenEntry == null || string.IsNullOrEmpty(tokenEntry.AccessToken))
        {
            throw new Exception("Shopify not authenticated");
        }
        
        var token = tokenEntry.AccessToken;

        // 1. Fetch from BC
        var item = await _bcService.FetchBCItemAsync(number);
        if (item == null) return null;

        // 2. Check existing Shopify product
        var (existingId, existingHandle) = await _shopifyService.FindProductBySkuAsync(shop, token, item.Number);
        if (existingHandle != null)
        {
            return existingHandle;
        }

        // 3. Create product
        var (newId, newHandle, defaultVariantId) = await _shopifyService.CreateProductAsync(shop, token, item);
        
        if (newId == null || defaultVariantId == null)
        {
            throw new Exception("Failed to create product or retrieve variant ID");
        }

        // 4. Update default variant
        await _shopifyService.UpdateVariantAsync(shop, token, defaultVariantId, newId, item);

        // 5. Publish
        var publicationId = await _shopifyService.GetOnlineStorePublicationIdAsync(shop, token);
        if (publicationId != null)
        {
            await _shopifyService.PublishToOnlineStoreAsync(shop, token, newId, publicationId);
        }

        // 6. Attach images
        var imageUrls = await _imageService.GetProductImageUrlsAsync(item.Number);
        if (imageUrls.Any())
        {
            await _shopifyService.AddProductImagesAsync(shop, token, newId, imageUrls);
        }

        return newHandle;
    }
}
