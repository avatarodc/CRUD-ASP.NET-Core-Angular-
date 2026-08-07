namespace GestionProduits.Produits.Api.Services.Interfaces;

public interface IImageService
{
    Task<string?> UploadProductImageAsync(int productId, Stream stream, string fileName, string contentType);
    Task<(Stream Data, string ContentType, string FileName)?> DownloadProductImageAsync(int productId);
}
