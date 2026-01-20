using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PVApp.NET.Models;

namespace PVApp.NET.Services;

public class ShopifyService
{
    private readonly HttpClient _httpClient;
    
    public ShopifyService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    private async Task<JsonNode?> GraphQLAsync(string shop, string token, string query, object? variables = null)
    {
        var url = $"https://{shop}/admin/api/2024-10/graphql.json";
        
        var payload = new
        {
            query,
            variables
        };

        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("X-Shopify-Access-Token", token);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(request);
        var content = await response.Content.ReadAsStringAsync();
        
        try
        {
            var json = JsonNode.Parse(content);
            if (json?["errors"] != null)
            {
                Console.WriteLine($"Shopify GraphQL Errors: {json["errors"]}");
            }
            return json;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error parsing Shopify response: {ex.Message}");
            return null;
        }
    }

    public async Task<(string? Id, string? Handle)> FindProductBySkuAsync(string shop, string token, string sku)
    {
        var query = @"
            query ($query: String!) {
              products(first: 1, query: $query) {
                edges {
                  node {
                    id
                    handle
                  }
                }
              }
            }";

        var result = await GraphQLAsync(shop, token, query, new { query = $"sku:{sku}" });
        
        if (result?["data"]?["products"]?["edges"] is JsonArray edges && edges.Count > 0)
        {
            var node = edges[0]?["node"];
            return (node?["id"]?.ToString(), node?["handle"]?.ToString());
        }

        return (null, null);
    }

    public async Task<(string? Id, string? Handle, string? DefaultVariantId)> CreateProductAsync(string shop, string token, BCItem item)
    {
        var mutation = @"
            mutation ($input: ProductInput!) {
              productCreate(input: $input) {
                product {
                  id
                  handle
                  variants(first: 1) {
                    edges {
                      node {
                        id
                      }
                    }
                  }
                }
                userErrors {
                  field
                  message
                }
              }
            }";

        var result = await GraphQLAsync(shop, token, mutation, new 
        { 
            input = new 
            { 
                title = item.DisplayName, 
                status = "ACTIVE" 
            } 
        });

        CheckUserErrors(result, "productCreate");

        var product = result?["data"]?["productCreate"]?["product"];
        var variantId = product?["variants"]?["edges"]?[0]?["node"]?["id"]?.ToString();
        
        return (product?["id"]?.ToString(), product?["handle"]?.ToString(), variantId);
    }

    public async Task UpdateVariantAsync(string shop, string token, string variantId, string productId, BCItem item)
    {
        var mutation = @"
            mutation ($productId: ID!, $variants: [ProductVariantsBulkInput!]!) {
              productVariantsBulkUpdate(
                productId: $productId,
                variants: $variants
              ) {
                userErrors {
                  field
                  message
                }
              }
            }";

        var result = await GraphQLAsync(shop, token, mutation, new 
        {
            productId,
            variants = new[] 
            {
                new 
                {
                    id = variantId,
                    price = item.UnitPrice.ToString(),
                    inventoryItem = new { sku = item.Number }
                }
            }
        });

        CheckUserErrors(result, "productVariantsBulkUpdate");
    }

    public async Task<string?> GetOnlineStorePublicationIdAsync(string shop, string token)
    {
        var query = @"
            query {
              publications(first: 20) {
                edges {
                  node {
                    id
                    name
                  }
                }
              }
            }";
            
        var result = await GraphQLAsync(shop, token, query);
        
        if (result?["data"]?["publications"]?["edges"] is JsonArray edges)
        {
            foreach (var edge in edges)
            {
                var node = edge?["node"];
                if (node?["name"]?.ToString() == "Online Store")
                {
                    return node?["id"]?.ToString();
                }
            }
        }
        return null;
    }

    public async Task PublishToOnlineStoreAsync(string shop, string token, string productId, string publicationId)
    {
        var mutation = @"
            mutation ($id: ID!, $input: [PublicationInput!]!) {
              publishablePublish(id: $id, input: $input) {
                userErrors {
                  field
                  message
                }
              }
            }";
            
        var result = await GraphQLAsync(shop, token, mutation, new 
        {
            id = productId,
            input = new[] { new { publicationId } }
        });
        
        CheckUserErrors(result, "publishablePublish");
    }

    public async Task AddProductImagesAsync(string shop, string token, string productId, List<string> imageUrls)
    {
        if (imageUrls == null || imageUrls.Count == 0) return;

        var mutation = @"
            mutation ($productId: ID!, $media: [CreateMediaInput!]!) {
              productCreateMedia(productId: $productId, media: $media) {
                userErrors {
                  field
                  message
                }
              }
            }";
            
        var mediaInput = imageUrls.Select(url => new 
        {
            originalSource = url,
            mediaContentType = "IMAGE"
        }).ToArray();

        var result = await GraphQLAsync(shop, token, mutation, new 
        {
            productId,
            media = mediaInput
        });
        
        var userErrors = result?["data"]?["productCreateMedia"]?["userErrors"] as JsonArray;
        if (userErrors != null && userErrors.Count > 0)
        {
             Console.WriteLine($"Image upload userErrors: {userErrors}");
        }
    }

    private void CheckUserErrors(JsonNode? result, string mutationName)
    {
        if (result?["errors"] != null) throw new Exception(result["errors"]?.ToString());
        
        var userErrors = result?["data"]?[mutationName]?["userErrors"] as JsonArray;
        if (userErrors != null && userErrors.Count > 0)
        {
            throw new Exception(userErrors[0]?["message"]?.ToString());
        }
    }
}
