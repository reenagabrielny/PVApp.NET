using System.ComponentModel.DataAnnotations;

namespace PVApp.NET.Data;

public class ShopToken
{
    [Key]
    public string Shop { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
}
