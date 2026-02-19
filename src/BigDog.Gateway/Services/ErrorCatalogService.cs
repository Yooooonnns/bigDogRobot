using System.Text.Json;

namespace BigDog.Gateway.Services;

public sealed class ErrorCatalogService : IErrorCatalogService
{
    private readonly ILogger<ErrorCatalogService> _logger;
    private readonly IReadOnlyDictionary<int, string> _catalog;

    public ErrorCatalogService(IWebHostEnvironment environment, ILogger<ErrorCatalogService> logger)
    {
        _logger = logger;
        _catalog = LoadCatalog(environment.ContentRootPath);
    }

    public string? Resolve(int? errorCode)
    {
        if (!errorCode.HasValue || errorCode.Value == 0)
        {
            return null;
        }

        return _catalog.TryGetValue(errorCode.Value, out var message)
            ? message
            : $"Unknown robot error ({errorCode.Value})";
    }

    public IReadOnlyDictionary<int, string> GetAll() => _catalog;

    private IReadOnlyDictionary<int, string> LoadCatalog(string contentRootPath)
    {
        var filePath = Path.Combine(contentRootPath, "Config", "error-codes.json");
        if (!File.Exists(filePath))
        {
            _logger.LogWarning("Error catalog not found at {FilePath}", filePath);
            return new Dictionary<int, string>();
        }

        try
        {
            var json = File.ReadAllText(filePath);
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
            var typed = new Dictionary<int, string>();

            foreach (var pair in map)
            {
                if (int.TryParse(pair.Key, out var code))
                {
                    typed[code] = pair.Value;
                }
            }

            return typed;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse error catalog JSON");
            return new Dictionary<int, string>();
        }
    }
}
