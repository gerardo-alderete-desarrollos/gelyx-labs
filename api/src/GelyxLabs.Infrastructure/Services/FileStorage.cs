namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Database-backed file storage (no external credentials needed).
/// Swap this implementation for R2/S3 when object storage is available.
/// </summary>
public sealed class FileStorage : IFileStorage
{
    private readonly AppDbContext _context;

    public FileStorage(AppDbContext context) => _context = context;

    public async Task<StoredFile> SaveAsync(byte[] content, string fileName, string contentType, string scope, string? accessToken, CancellationToken cancellationToken)
    {
        var file = new StoredFile
        {
            FileName = Path.GetFileName(fileName),
            ContentType = contentType,
            SizeBytes = content.LongLength,
            Content = content,
            Scope = scope,
            AccessToken = accessToken
        };
        await _context.StoredFiles.AddAsync(file, cancellationToken);
        return file;
    }

    public Task<StoredFile?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _context.StoredFiles.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _context.SaveChangesAsync(cancellationToken);
}
