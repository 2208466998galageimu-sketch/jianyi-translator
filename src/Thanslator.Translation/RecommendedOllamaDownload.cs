using System.Net;
using System.Text.Json;

namespace Thanslator.Translation;

public static class RecommendedOllamaDownload
{
    private const string Registry = "https://registry.ollama.ai/v2/library/qwen2.5/";

    public static HttpClient CreateClient() => new(new RegistryRedirect(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    })) { Timeout = Timeout.InfiniteTimeSpan };

    public static async Task InstallAsync(HttpClient http, string root, string tag,
        IProgress<string>? progress, CancellationToken token)
    {
        var model = LocalModelDownloads.Recommended.FirstOrDefault(entry => entry.Tag == tag)
            ?? throw new ArgumentException("请选择列表中的本机模型。", nameof(tag));
        var version = tag[(tag.IndexOf(':') + 1)..];
        var cache = ModelStorage.ManagedDirectory(root, Path.Combine(root, "downloads", "ollama-catalog"));
        var manifest = new ModelArtifact(version + ".json", Registry + "manifests/" + version,
            model.ManifestBytes, model.ManifestSha256);
        await ModelFileDownload.EnsureAsync(http, cache, manifest, null, token);
        var manifestBytes = await File.ReadAllBytesAsync(Path.Combine(cache, manifest.Path), token);
        using var json = JsonDocument.Parse(manifestBytes);
        var files = json.RootElement.GetProperty("layers").EnumerateArray().Append(json.RootElement.GetProperty("config"))
            .Select(layer =>
            {
                var digest = layer.GetProperty("digest").GetString();
                if (digest is not { Length: 71 } || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                    !digest.AsSpan(7).ContainsOnlyHex()) throw new InvalidDataException("官方模型清单中的校验值无效。");
                return new ModelArtifact("sha256-" + digest[7..], Registry + "blobs/" + digest,
                    layer.GetProperty("size").GetInt64(), digest[7..]);
            }).ToArray();
        if (files.Sum(file => file.Size) != model.DownloadBytes)
            throw new InvalidDataException("官方模型文件大小与内置清单不符。");
        var blobs = ModelStorage.ManagedDirectory(root, Path.Combine(root, "llm", "blobs"));
        var next = ModelFileDownload.Inspect(blobs, files);
        ModelFileDownload.RequireSpace(blobs, next.RemainingBytes + 32L * 1024 * 1024);
        await ModelFileDownload.EnsurePackageAsync(http, blobs, files, progress, token, fileLimit: model.DownloadBytes);
        progress?.Report("正在登记本机模型…");
        foreach (var layout in new[] { "manifests/registry.ollama.ai", "manifests-v2/ollama.com" })
        {
            var directory = ModelStorage.ManagedDirectory(root, Path.Combine(root, "llm", layout, "library", "qwen2.5"));
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, version);
            if (File.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("本机模型清单位置包含链接，请选择其他目录。");
            var pending = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                await File.WriteAllBytesAsync(pending, manifestBytes, token);
                token.ThrowIfCancellationRequested();
                File.Move(pending, target, overwrite: true);
            }
            finally { File.Delete(pending); }
        }
    }

    private static bool ContainsOnlyHex(this ReadOnlySpan<char> digest)
    {
        foreach (var character in digest)
            if (!Uri.IsHexDigit(character)) return false;
        return true;
    }

    internal sealed class RegistryRedirect(HttpMessageHandler transport) : DelegatingHandler(transport)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var uri = request.RequestUri!;
            for (var hop = 0; hop < 4; hop++)
            {
                // TLS authenticates the fixed vendor hosts even when a local proxy provides their DNS addresses.
                if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.Host is not
                    ("registry.ollama.ai" or "ollama.com" or "dd20bb891979d25aebc8bec07b2b3bbc.r2.cloudflarestorage.com"))
                    throw new InvalidDataException("模型下载跳转到了未登记的地址，请更新简译后重试。");
                using var outgoing = new HttpRequestMessage(HttpMethod.Get, uri);
                outgoing.Headers.Range = request.Headers.Range;
                outgoing.Headers.UserAgent.ParseAdd("Jianyi");
                var response = await base.SendAsync(outgoing, token);
                if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Redirect or
                    HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect))
                    return response;
                var redirect = response.Headers.Location;
                response.Dispose();
                if (redirect is null) throw new InvalidDataException("模型下载地址缺失。");
                uri = new Uri(uri, redirect);
            }
            throw new InvalidDataException("模型下载跳转次数过多。");
        }
    }
}
