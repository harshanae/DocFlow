using System.Security.Cryptography;
using System.Text.Json;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using DocFlow.API.Contracts.Documents;
using DocFlow.Domain.Abstractions;
using DocFlow.Domain.Documents;
using DocFlow.Domain.Outbox;
using DocFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DocFlow.API.Controllers;

[ApiController]
[Route("documents")]
public sealed class DocumentsController(
    DocFlowDbContext db,
    BlobServiceClient blobServiceClient,
    ITenantContext tenantContext) : ControllerBase
{
    private const long MaxFileSizeBytes = 20 * 1024 * 1024; // 20 MB
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".xml"
    };

    [HttpPost]
    [Authorize(Policy = "CanUpload")]
    [RequestSizeLimit(MaxFileSizeBytes)]
    public async Task<IActionResult> Upload(
        IFormFile file,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "File is required and cannot be empty." });

        if (file.Length > MaxFileSizeBytes)
            return BadRequest(new { error = $"File exceeds the {MaxFileSizeBytes / (1024 * 1024)} MB limit." });

        var extension = Path.GetExtension(file.FileName);
        
        if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
            return BadRequest(new { error = "Unsupported file type. Allowed: PDF, PNG, JPG, XML." });

        var tenantId = tenantContext.TenantId
            ?? throw new UnauthorizedAccessException("Missing tenant context.");

        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        // 1. Check Idempotency-Key duplicate (scoped to tenant via Global Query Filter)
        if (normalizedKey is not null)
        {
            var existingByKey = await db.Documents.AsNoTracking()
                .FirstOrDefaultAsync(d => d.IdempotencyKey == normalizedKey, ct);
            
            if (existingByKey is not null)
                return AcceptedAtAction(nameof(GetById), new { id = existingByKey.Id },
                    new UploadDocumentResponse(existingByKey.Id, existingByKey.Status.ToString(), Duplicate: true));
        }

        // 2. Compute SHA-256 content hash and check per-tenant content duplicate
        await using var stream = file.OpenReadStream();
        var hashBytes = await SHA256.HashDataAsync(stream, ct);
        var contentHash = Convert.ToHexStringLower(hashBytes);

        var existingByHash = await db.Documents.AsNoTracking()
            .FirstOrDefaultAsync(d => d.ContentHashSha256 == contentHash, ct);
        
        if (existingByHash is not null)
            return AcceptedAtAction(nameof(GetById), new { id = existingByHash.Id },
                new UploadDocumentResponse(existingByHash.Id, existingByHash.Status.ToString(), Duplicate: true));

        // 3. Create Document entity & upload file to Azurite Blob Storage
        var safeFileName = Path.GetFileName(file.FileName);
        var blobName = $"{tenantId}/{Guid.NewGuid()}/{safeFileName}";
        var doc = Document.Create(
            tenantId: tenantId,
            fileName: safeFileName,
            contentType: string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            sizeBytes: file.Length,
            blobName: blobName,
            contentHashSha256: contentHash,
            idempotencyKey: normalizedKey);

        var container = blobServiceClient.GetBlobContainerClient("invoices");
        await container.CreateIfNotExistsAsync(cancellationToken: ct);

        stream.Position = 0;
        await container.GetBlobClient(blobName).UploadAsync(
            stream,
            new BlobHttpHeaders { ContentType = doc.ContentType },
            cancellationToken: ct);

        // 4. Persist metadata row (handle concurrent duplicate race via Postgres 23505)
        db.Documents.Add(doc);
        var outboxMessage = new OutboxMessage(
                "DocumentUploaded",
                JsonSerializer.Serialize(
                    new {
                        doc.Id,
                        doc.TenantId,
                        doc.BlobName,
                        doc.ContentType
                    }));
        db.OutboxMessages.Add(outboxMessage);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            var existing = await db.Documents.AsNoTracking()
                .FirstOrDefaultAsync(d => d.ContentHashSha256 == contentHash || (normalizedKey != null && d.IdempotencyKey == normalizedKey), ct);
            if (existing is not null)
                return AcceptedAtAction(nameof(GetById), new { id = existing.Id },
                    new UploadDocumentResponse(existing.Id, existing.Status.ToString(), Duplicate: true));
            throw;
        }

        return AcceptedAtAction(
            nameof(GetById),
            new { id = doc.Id },
            new UploadDocumentResponse(doc.Id, doc.Status.ToString(), Duplicate: false));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        // Global Query Filter ensures cross-tenant access returns null -> 404 Not Found
        var doc = await db.Documents.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, ct);

        if (doc is null)
            return NotFound();

        return Ok(new DocumentStatusResponse(
            doc.Id,
            doc.FileName,
            doc.ContentType,
            doc.SizeBytes,
            doc.Status.ToString(),
            doc.FailureReason,
            doc.CreatedAtUtc,
            doc.UpdatedAtUtc));
    }
}
