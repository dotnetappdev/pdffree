using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FreePdf.AspNetCore;
using FreePdf.Tests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FreePdf.AspNetCore.Tests
{
    public sealed class EndpointTests : IAsyncLifetime
    {
        private WebApplication _app = null!;
        private HttpClient _client = null!;

        public async Task InitializeAsync()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddFreePdf(o => o.MaxDpi = 200);
            builder.Services.AddSingleton<IPdfSourceProvider>(new InMemorySource(new Dictionary<string, byte[]>
            {
                ["three"] = TestPdf.ThreePages(),
                ["broken"] = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 },
            }));
            _app = builder.Build();
            _app.MapFreePdf();
            await _app.StartAsync();
            _client = _app.GetTestClient();
        }

        public async Task DisposeAsync()
        {
            _client.Dispose();
            await _app.DisposeAsync();
        }

        [Fact]
        public async Task Page_ReturnsPng()
        {
            var response = await _client.GetAsync("/pdf/three/page/0");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
            response.Headers.CacheControl!.ToString().Should().Contain("max-age=3600");
            Images.IsPng(await response.Content.ReadAsByteArrayAsync()).Should().BeTrue();
        }

        [Theory]
        [InlineData("jpeg", "image/jpeg")]
        [InlineData("jpg", "image/jpeg")]
        [InlineData("webp", "image/webp")]
        public async Task Page_HonoursFormat(string format, string contentType)
        {
            var response = await _client.GetAsync($"/pdf/three/page/1?format={format}&dpi=50");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be(contentType);
        }

        [Theory]
        [InlineData("/pdf/missing/page/0")]
        [InlineData("/pdf/three/page/3")]
        [InlineData("/pdf/three/page/-1")]
        public async Task Page_NotFound(string url)
        {
            var response = await _client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Theory]
        [InlineData("dpi=abc")]
        [InlineData("dpi=0")]
        [InlineData("dpi=201")]
        [InlineData("format=gif")]
        public async Task Page_BadQuery_Returns400(string query)
        {
            var response = await _client.GetAsync("/pdf/three/page/0?" + query);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Info_ReturnsPagesAndMetadata()
        {
            var json = await _client.GetStringAsync("/pdf/three/info");
            using var doc = JsonDocument.Parse(json);
            doc.RootElement.GetProperty("pageCount").GetInt32().Should().Be(3);
            doc.RootElement.GetProperty("pages")[0].GetProperty("width").GetDouble().Should().Be(595);
            doc.RootElement.GetProperty("metadata").GetProperty("title").GetString().Should().Be("Three Pages");
        }

        [Theory]
        [InlineData("/pdf/broken/info")]
        [InlineData("/pdf/broken/page/0")]
        public async Task CorruptPdf_Returns422(string url)
        {
            var response = await _client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Unreadable PDF");
        }

        [Theory]
        [InlineData("viewer.js", "text/javascript", "FreePdfViewer")]
        [InlineData("viewer.css", "text/css", ".freepdf-viewer")]
        public async Task ViewerAssets_AreServed(string file, string contentType, string expected)
        {
            var response = await _client.GetAsync("/pdf/_viewer/" + file + "?v=1");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be(contentType);
            response.Headers.CacheControl!.ToString().Should().Contain("immutable", "the URL carries the package version");
            (await response.Content.ReadAsStringAsync()).Should().Contain(expected);

            (await _client.GetAsync("/pdf/_viewer/other.js")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        private sealed class InMemorySource : IPdfSourceProvider
        {
            private readonly IReadOnlyDictionary<string, byte[]> _files;

            public InMemorySource(IReadOnlyDictionary<string, byte[]> files) => _files = files;

            public Task<Stream?> OpenAsync(string id, CancellationToken cancellationToken)
                => Task.FromResult<Stream?>(_files.TryGetValue(id, out var b) ? new MemoryStream(b) : null);
        }
    }
}
