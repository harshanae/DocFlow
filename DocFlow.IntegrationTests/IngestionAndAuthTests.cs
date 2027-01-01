using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using DocFlow.API.Contracts.Documents;
using DocFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocFlow.IntegrationTests;

[Collection(DocFlowTestCollection.Name)]
public sealed class IngestionAndAuthTests(DocFlowTestFixture fixture)
{
    private static MultipartFormDataContent CreatePdfUpload(string content, string fileName = "invoice.pdf")
    {
        var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes($"%PDF-1.4\n{content}"));
        bytes.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(bytes, "file", fileName);
        return form;
    }

    [Fact]
    public async Task Upload_WithoutToken_Returns401()
    {
        using var client = fixture.Factory.CreateClient();
        using var form = CreatePdfUpload(Guid.NewGuid().ToString());

        var response = await client.PostAsync("/documents", form);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_WithExpiredToken_Returns401()
    {
        using var client = fixture.CreateAuthorizedClient(expired: true);
        using var form = CreatePdfUpload(Guid.NewGuid().ToString());

        var response = await client.PostAsync("/documents", form);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_WithWrongAudience_Returns401()
    {
        using var client = fixture.CreateAuthorizedClient(audience: "some-other-api");
        using var form = CreatePdfUpload(Guid.NewGuid().ToString());

        var response = await client.PostAsync("/documents", form);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_MissingTenantIdClaim_Returns401FromMiddleware()
    {
        using var client = fixture.CreateAuthorizedClient(tenantId: null);
        using var form = CreatePdfUpload(Guid.NewGuid().ToString());

        var response = await client.PostAsync("/documents", form);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_MissingWriteScope_Returns403()
    {
        using var client = fixture.CreateAuthorizedClient(scopes: "documents:read");
        using var form = CreatePdfUpload(Guid.NewGuid().ToString());

        var response = await client.PostAsync("/documents", form);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upload_ValidRequest_PersistsDocumentAndOutboxAtomically()
    {
        var tenantId = $"tenant-{Guid.NewGuid():N}";
        using var client = fixture.CreateAuthorizedClient(tenantId: tenantId);
        using var form = CreatePdfUpload($"unique-{Guid.NewGuid()}");

        var response = await client.PostAsync("/documents", form);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var body = await response.Content.ReadFromJsonAsync<UploadDocumentResponse>();
        Assert.NotNull(body);
        Assert.False(body.Duplicate);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();

        var doc = await db.Documents.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.Id == body.DocumentId);
        Assert.NotNull(doc);
        Assert.Equal(tenantId, doc.TenantId);

        var outboxExists = await db.OutboxMessages
            .AnyAsync(o => o.Type == "DocumentUploaded" && o.Payload.Contains(body.DocumentId.ToString()));
        Assert.True(outboxExists);
    }

    [Fact]
    public async Task Upload_DuplicateContent_ReturnsSameDocumentIdWithDuplicateTrue()
    {
        var tenantId = $"tenant-{Guid.NewGuid():N}";
        var sameContent = $"duplicate-test-{Guid.NewGuid()}";
        using var client = fixture.CreateAuthorizedClient(tenantId: tenantId);

        using var form1 = CreatePdfUpload(sameContent);
        var first = await (await client.PostAsync("/documents", form1))
            .Content.ReadFromJsonAsync<UploadDocumentResponse>();

        using var form2 = CreatePdfUpload(sameContent);
        var secondResponse = await client.PostAsync("/documents", form2);
        var second = await secondResponse.Content.ReadFromJsonAsync<UploadDocumentResponse>();

        Assert.Equal(HttpStatusCode.Accepted, secondResponse.StatusCode);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first.DocumentId, second.DocumentId);
        Assert.True(second.Duplicate);
    }

    [Fact]
    public async Task GetById_CrossTenantRequest_Returns404Not403()
    {
        using var clientA = fixture.CreateAuthorizedClient(tenantId: $"tenant-a-{Guid.NewGuid():N}");
        using var clientB = fixture.CreateAuthorizedClient(tenantId: $"tenant-b-{Guid.NewGuid():N}");
        
        using var form = CreatePdfUpload($"secret-invoice-{Guid.NewGuid()}");

        var upload = await (await clientA.PostAsync("/documents", form))
            .Content.ReadFromJsonAsync<UploadDocumentResponse>();
        Assert.NotNull(upload);

        // Tenant A can read its own document
        var okResponse = await clientA.GetAsync($"/documents/{upload.DocumentId}");
        Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);

        // Tenant B gets 404 (not 403) so ID existence is never leaked
        var crossTenantResponse = await clientB.GetAsync($"/documents/{upload.DocumentId}");
        Assert.Equal(HttpStatusCode.NotFound, crossTenantResponse.StatusCode);
    }
}
