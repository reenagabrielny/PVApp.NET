namespace PVApp.NET.Services;

public class ImageService
{
    private readonly HttpClient _httpClient;

    public ImageService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<string>> GetProductImageUrlsAsync(string sku)
    {
        var urls = new List<string>();
        const int MAX_IMAGES = 8;

        for (int i = 1; i <= MAX_IMAGES; i++)
        {
            var url = $"https://images.gabrielny.com/assets/{sku}-{i}.jpg?h=500&w=500";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Head, url);
                var response = await _httpClient.SendAsync(request);
                
                if (!response.IsSuccessStatusCode) break;
                urls.Add(url);
            }
            catch
            {
                break;
            }
        }
        return urls;
    }
}
