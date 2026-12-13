#nullable enable

using System.Net;
using AIGuiders.Platform.Execution.Graphs.Mermaid;
using AIGuiders.Platform.Modeling.Graphs;
using DashSpec.Plugin.GraphRender.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace DashSpec.Plugin.GraphRender.Endpoints;

public static class GraphRenderEndpoints
{
    public static IEndpointRouteBuilder MapDashSpecGraphRenderEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/graph-render");

        group.MapGet("/capabilities", (DashSpecGraphRenderService service) =>
            Results.Ok(service.GetCapabilities()));

        group.MapGet("/mermaid", async (
            string path,
            string? focus,
            string? direction,
            bool? includeTypes,
            bool? groupByScope,
            DashSpecGraphRenderService service,
            CancellationToken ct) =>
        {
            var dir = ParseDirection(direction);
            var outcome = await service.RenderModuleAsync(
                path,
                focus,
                outputFormat: null,
                direction: dir,
                includeTypes: includeTypes ?? false,
                groupByScope: groupByScope ?? false,
                ct: ct);
            if (!outcome.Success || string.IsNullOrEmpty(outcome.MermaidSource))
            {
                return Results.BadRequest(new { error = outcome.ErrorMessage ?? "Could not build Mermaid graph.", outcome.GraphKind });
            }

            return Results.Text(outcome.MermaidSource, "text/plain; charset=utf-8");
        });

        group.MapGet("/svg", async (
            string path,
            string? focus,
            string? direction,
            string? engine,
            bool? includeTypes,
            bool? groupByScope,
            HttpResponse response,
            DashSpecGraphRenderService service,
            CancellationToken ct) =>
        {
            var dir = ParseDirection(direction);
            var eng = ParseEngine(engine);
            var outcome = await service.RenderModuleAsync(
                path,
                focus,
                MermaidOutputFormat.Svg,
                dir,
                eng,
                includeTypes ?? false,
                groupByScope ?? false,
                ct);
            if (!outcome.Success || outcome.RenderResult is null || string.IsNullOrEmpty(outcome.RenderResult.TextContent))
            {
                return Results.Json(
                    new { error = outcome.ErrorMessage ?? "SVG render failed.", outcome.GraphKind },
                    statusCode: outcome.ErrorMessage?.Contains("mmdc", StringComparison.OrdinalIgnoreCase) == true ? 503 : 400);
            }

            response.Headers["X-GraphRender-Engine"] = outcome.RenderResult.EngineUsed;
            return Results.Text(outcome.RenderResult.TextContent, "image/svg+xml; charset=utf-8");
        });

        group.MapGet("/png", async (
            string path,
            string? focus,
            string? direction,
            bool? includeTypes,
            bool? groupByScope,
            DashSpecGraphRenderService service,
            CancellationToken ct) =>
        {
            var dir = ParseDirection(direction);
            var outcome = await service.RenderModuleAsync(
                path,
                focus,
                MermaidOutputFormat.Png,
                dir,
                MermaidRenderEngine.MermaidCli,
                includeTypes ?? false,
                groupByScope ?? false,
                ct);
            if (!outcome.Success || outcome.RenderResult is null || outcome.RenderResult.Bytes.Length == 0)
            {
                return Results.Json(
                    new { error = outcome.ErrorMessage ?? "PNG render failed.", outcome.GraphKind },
                    statusCode: 503);
            }

            return Results.File(outcome.RenderResult.Bytes, "image/png");
        });

        group.MapGet("/view", async (
            string path,
            string? focus,
            string? direction,
            string? engine,
            bool? includeTypes,
            bool? groupByScope,
            DashSpecGraphRenderService service,
            CancellationToken ct) =>
        {
            var dir = ParseDirection(direction);
            var eng = ParseEngine(engine);
            var outcome = await service.RenderModuleAsync(
                path,
                focus,
                MermaidOutputFormat.Svg,
                dir,
                eng,
                includeTypes ?? false,
                groupByScope ?? false,
                ct);
            if (!outcome.Success || outcome.RenderResult is null || string.IsNullOrEmpty(outcome.RenderResult.TextContent))
            {
                return Results.BadRequest(new { error = outcome.ErrorMessage ?? "Render failed.", outcome.GraphKind });
            }

            var html = BuildPanZoomHtml(
                path,
                focus,
                outcome.RenderResult.EngineUsed,
                outcome.RenderResult.TextContent);
            return Results.Content(html, "text/html; charset=utf-8");
        });

        return endpoints;
    }

    private static string BuildPanZoomHtml(string path, string? focus, string engineUsed, string svgMarkup)
    {
        var encPath = Uri.EscapeDataString(path);
        var focusQs = string.IsNullOrWhiteSpace(focus) ? "" : $"&focus={Uri.EscapeDataString(focus)}";
        var title = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(focus) ? path : $"{path} · {focus}");

        return $$"""
<!DOCTYPE html>
<html lang="ru">
<head>
  <meta charset="utf-8" />
  <title>Flowchart: {{title}}</title>
  <style>
    html, body { margin:0; padding:0; height:100%; background:#090d16; color:#e2e8f0; font-family:Segoe UI,system-ui,sans-serif; overflow:hidden; }
    .shell { display:flex; flex-direction:column; height:100vh; }
    .bar { display:flex; align-items:center; justify-content:space-between; gap:12px; padding:8px 14px; background:#0f172a; border-bottom:1px solid rgba(148,163,184,0.2); font-size:13px; }
    .controls { display:flex; align-items:center; gap:6px; }
    .btn { background:#1e293b; color:#e2e8f0; border:1px solid rgba(148,163,184,0.3); border-radius:5px; padding:4px 10px; cursor:pointer; font-size:12px; text-decoration:none; }
    .btn:hover { background:#334155; }
    .viewport { flex:1; position:relative; overflow:hidden; cursor:grab; user-select:none; }
    .viewport.dragging { cursor:grabbing; }
    .stage { position:absolute; top:0; left:0; transform-origin:0 0; will-change:transform; }
    .stage svg { display:block; }
  </style>
</head>
<body>
  <div class="shell">
    <div class="bar">
      <div><strong>{{title}}</strong> <span style="opacity:0.65;margin-left:8px;">({{WebUtility.HtmlEncode(engineUsed)}})</span></div>
      <div class="controls">
        <button class="btn" id="btn-out" title="Уменьшить">−</button>
        <span id="zoom-pct" style="min-width:44px;text-align:center;">100%</span>
        <button class="btn" id="btn-in" title="Увеличить">+</button>
        <button class="btn" id="btn-fit" title="Вписать в экран">Fit</button>
        <button class="btn" id="btn-100" title="Масштаб 1:1">100%</button>
        <a class="btn" href="/api/graph-render/mermaid?path={{encPath}}{{focusQs}}" target="_blank">MMD</a>
        <a class="btn" href="/api/graph-render/svg?path={{encPath}}{{focusQs}}" target="_blank">Raw SVG</a>
        <a class="btn" href="/api/graph-render/png?path={{encPath}}{{focusQs}}" target="_blank">PNG</a>
      </div>
    </div>
    <div class="viewport" id="vp">
      <div class="stage" id="stage">{{svgMarkup}}</div>
    </div>
  </div>
  <script>
    (function () {
      const vp = document.getElementById('vp');
      const stage = document.getElementById('stage');
      const pctEl = document.getElementById('zoom-pct');
      const svg = stage.querySelector('svg');
      if (!svg) return;

      let natW = parseFloat(svg.getAttribute('width')) || 800;
      let natH = parseFloat(svg.getAttribute('height')) || 600;
      const vb = svg.viewBox && svg.viewBox.baseVal;
      if (vb && vb.width > 0 && vb.height > 0) {
        natW = vb.width;
        natH = vb.height;
      }
      svg.setAttribute('width', String(natW));
      svg.setAttribute('height', String(natH));

      let scale = 1, tx = 20, ty = 20, dragging = false, startX = 0, startY = 0, startTx = 0, startTy = 0;
      function apply() {
        stage.style.transform = `translate(${tx}px, ${ty}px) scale(${scale})`;
        pctEl.textContent = Math.round(scale * 100) + '%';
      }
      function fit() {
        const vw = Math.max(100, vp.clientWidth - 40);
        const vh = Math.max(100, vp.clientHeight - 40);
        scale = Math.min(1.5, vw / natW, vh / natH);
        tx = (vp.clientWidth - natW * scale) / 2;
        ty = Math.max(20, (vp.clientHeight - natH * scale) / 2);
        apply();
      }
      function zoomAt(factor, cx, cy) {
        const next = Math.min(8, Math.max(0.08, scale * factor));
        const ratio = next / scale;
        tx = cx - (cx - tx) * ratio;
        ty = cy - (cy - ty) * ratio;
        scale = next;
        apply();
      }

      vp.addEventListener('pointerdown', (e) => {
        if (e.button !== 0) return;
        dragging = true;
        vp.classList.add('dragging');
        startX = e.clientX; startY = e.clientY;
        startTx = tx; startTy = ty;
        vp.setPointerCapture(e.pointerId);
      });
      vp.addEventListener('pointermove', (e) => {
        if (!dragging) return;
        tx = startTx + (e.clientX - startX);
        ty = startTy + (e.clientY - startY);
        apply();
      });
      vp.addEventListener('pointerup', () => { dragging = false; vp.classList.remove('dragging'); });
      vp.addEventListener('wheel', (e) => {
        e.preventDefault();
        const rect = vp.getBoundingClientRect();
        zoomAt(e.deltaY < 0 ? 1.15 : 1 / 1.15, e.clientX - rect.left, e.clientY - rect.top);
      }, { passive: false });

      document.getElementById('btn-in').onclick = () => zoomAt(1.25, vp.clientWidth / 2, vp.clientHeight / 2);
      document.getElementById('btn-out').onclick = () => zoomAt(1 / 1.25, vp.clientWidth / 2, vp.clientHeight / 2);
      document.getElementById('btn-fit').onclick = fit;
      document.getElementById('btn-100').onclick = () => { scale = 1; tx = 20; ty = 20; apply(); };
      window.addEventListener('resize', fit);
      fit();
    })();
  </script>
</body>
</html>
""";
    }

    private static MermaidDirection ParseDirection(string? raw) =>
        (raw ?? "LR").Trim().ToUpperInvariant() switch
        {
            "TD" or "TB" => MermaidDirection.TD,
            "RL" => MermaidDirection.RL,
            "BT" => MermaidDirection.BT,
            _ => MermaidDirection.LR,
        };

    private static MermaidRenderEngine ParseEngine(string? raw) =>
        (raw ?? "auto").Trim().ToLowerInvariant() switch
        {
            "mmdc" or "cli" => MermaidRenderEngine.MermaidCli,
            "builtin" or "builtin-svg" or "svg" => MermaidRenderEngine.BuiltinSvg,
            _ => MermaidRenderEngine.Auto,
        };
}
