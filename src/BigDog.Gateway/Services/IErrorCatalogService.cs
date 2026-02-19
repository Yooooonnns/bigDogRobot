namespace BigDog.Gateway.Services;

public interface IErrorCatalogService
{
    string? Resolve(int? errorCode);
    IReadOnlyDictionary<int, string> GetAll();
}
