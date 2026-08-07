using GestionProduits.Produits.Api.Data;
using GestionProduits.Produits.Api.Services.Interfaces;
using Minio;
using Minio.DataModel.Args;

namespace GestionProduits.Produits.Api.Services.Implementations;

public class ImageService : IImageService
{
    private readonly IMinioClient _minio;
    private readonly ProduitsDbContext _db;
    private readonly ICacheService _cache;
    private readonly ILogger<ImageService> _logger;
    private readonly string _bucket;

    public ImageService(
        IMinioClient minio,
        ProduitsDbContext db,
        ICacheService cache,
        IConfiguration config,
        ILogger<ImageService> logger)
    {
        _minio  = minio;
        _db     = db;
        _cache  = cache;
        _logger = logger;
        _bucket = config["MinIO:BucketName"] ?? "produits-images";
    }

    private async Task EnsureBucketAsync()
    {
        bool exists = await _minio.BucketExistsAsync(new BucketExistsArgs().WithBucket(_bucket));
        if (!exists)
        {
            await _minio.MakeBucketAsync(new MakeBucketArgs().WithBucket(_bucket));
            _logger.LogInformation("Bucket MinIO {Bucket} créé", _bucket);
        }
    }

    public async Task<string?> UploadProductImageAsync(int productId, Stream stream, string fileName, string contentType)
    {
        var produit = await _db.Produits.FindAsync(productId);
        if (produit is null) return null;

        await EnsureBucketAsync();

        var ext       = Path.GetExtension(fileName).ToLowerInvariant();
        var objectKey = $"produit-{productId}{ext}";

        await _minio.PutObjectAsync(new PutObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectKey)
            .WithStreamData(stream)
            .WithObjectSize(stream.Length)
            .WithContentType(contentType));

        _logger.LogInformation("Image uploadée dans MinIO: {Bucket}/{Key} ({Size} bytes)",
            _bucket, objectKey, stream.Length);

        produit.ImageUrl  = objectKey;
        produit.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _cache.RemoveAsync($"produits:{productId}");
        await _cache.RemoveAsync("produits:all");

        return objectKey;
    }

    public async Task<(Stream Data, string ContentType, string FileName)?> DownloadProductImageAsync(int productId)
    {
        var produit = await _db.Produits.FindAsync(productId);
        if (produit?.ImageUrl is null) return null;

        var objectKey = produit.ImageUrl;
        var ms        = new MemoryStream();

        await _minio.GetObjectAsync(new GetObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectKey)
            .WithCallbackStream(s => s.CopyTo(ms)));

        ms.Position = 0;

        var ext         = Path.GetExtension(objectKey).TrimStart('.');
        var contentType = ext switch
        {
            "png"  => "image/png",
            "gif"  => "image/gif",
            "webp" => "image/webp",
            _      => "image/jpeg"
        };
        var dlFileName = $"produit-{productId}{Path.GetExtension(objectKey)}";

        return (ms, contentType, dlFileName);
    }
}
