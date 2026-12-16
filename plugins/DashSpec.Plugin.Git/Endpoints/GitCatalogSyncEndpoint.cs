using System.Text.Json;
using DashSpec.Abstractions.Hosting;
using DashSpec.Plugin.Git.Configuration;
using DashSpec.Plugin.Git.Security;
using DashSpec.Plugin.Git.Services;
using Microsoft.AspNetCore.Http;

namespace DashSpec.Plugin.Git.Endpoints;

public static class GitCatalogSyncEndpoint
{
    public static async Task<IResult> HandleAsync(
        HttpContext context,
        GitCatalogOptions git,
        IHostAccessValidator accessValidator,
        GitCatalogSyncService syncService,
        CancellationToken cancellationToken)
    {
        context.Request.EnableBuffering();
        using var buffer = new MemoryStream();
        await context.Request.Body.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        var rawBody = buffer.ToArray();

        if (!CatalogSyncWebhookAuth.TryAuthorize(
                context.Request,
                rawBody,
                git,
                accessValidator,
                out var authStatus,
                out var authError))
        {
            return Results.Json(new { status = "error", error = authError }, statusCode: authStatus);
        }

        if (!syncService.IsEnabled)
        {
            return Results.Json(
                new { status = "disabled", error = "catalog_git is not enabled." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (!TryMatchRepoFilter(rawBody, git, out var skipReason))
        {
            return Results.Json(new { status = "skipped", reason = skipReason });
        }

        var result = await syncService.SyncAsync(cancellationToken).ConfigureAwait(false);
        return Results.Json(
            new
            {
                status = result.Status,
                changed = result.Changed,
                catalogPath = result.CatalogPath,
            },
            statusCode: result.HttpStatus);
    }

    private static bool TryMatchRepoFilter(byte[] rawBody, GitCatalogOptions git, out string? skipReason)
    {
        skipReason = null;
        var expectedRepo = git.SyncRepoSlug?.Trim();
        var expectedBranch = string.IsNullOrWhiteSpace(git.Branch) ? "main" : git.Branch.Trim();
        if (rawBody.Length == 0)
        {
            return true;
        }

        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;
            var repo = ReadRepo(root);
            var branch = ReadBranch(root);

            if (!string.IsNullOrEmpty(expectedRepo)
                && !string.IsNullOrEmpty(repo)
                && !string.Equals(repo, expectedRepo, StringComparison.OrdinalIgnoreCase))
            {
                skipReason = $"repo '{repo}' does not match sync_repo_slug '{expectedRepo}'";
                return false;
            }

            if (!string.IsNullOrEmpty(branch)
                && !string.Equals(branch, expectedBranch, StringComparison.OrdinalIgnoreCase))
            {
                skipReason = $"branch '{branch}' does not match catalog_git.branch '{expectedBranch}'";
                return false;
            }
        }
        catch (JsonException)
        {
            // Non-JSON body: still allow a manual trigger.
        }

        return true;
    }

    private static string? ReadRepo(JsonElement root)
    {
        if (root.TryGetProperty("repo", out var repo))
        {
            return repo.GetString();
        }

        if (root.TryGetProperty("refs", out var refs)
            && refs.TryGetProperty("repo", out var refsRepo))
        {
            return refsRepo.GetString();
        }

        return null;
    }

    private static string? ReadBranch(JsonElement root)
    {
        if (root.TryGetProperty("branch", out var branch))
        {
            return branch.GetString();
        }

        if (root.TryGetProperty("payload", out var payload)
            && payload.TryGetProperty("branch", out var payloadBranch))
        {
            return payloadBranch.GetString();
        }

        if (root.TryGetProperty("ref", out var refElement))
        {
            var value = refElement.GetString();
            if (!string.IsNullOrEmpty(value) && value.StartsWith("refs/heads/", StringComparison.Ordinal))
            {
                return value["refs/heads/".Length..];
            }
        }

        if (root.TryGetProperty("payload", out var payloadElement)
            && payloadElement.TryGetProperty("ref", out var payloadRef))
        {
            var value = payloadRef.GetString();
            if (!string.IsNullOrEmpty(value) && value.StartsWith("refs/heads/", StringComparison.Ordinal))
            {
                return value["refs/heads/".Length..];
            }
        }

        return null;
    }
}
