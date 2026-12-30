using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AlertaFen.Domain.Salud;

namespace AlertaFen.Infrastructure.Fuentes.Cdc;

/// <summary>
/// Lee la sala situacional diaria del CDC-MINSA. No tiene API: es una página Shiny que envía sus tablas por WebSocket.
/// Se pide lo mismo que al abrir la pestaña "Por distrito", en una sola conexión de pocos segundos.
/// </summary>
public sealed class SalaDiaria(Uri direccion, TimeProvider reloj)
{
    private const int MaximoBytes = 5_000_000;
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(60);

    public async Task<IReadOnlyList<ReporteSalud>> LeerAsync(CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(Espera);
        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri(direccion, $"__sockjs__/n={Azar()}/000/{Azar()}/websocket"), limite.Token);

        // La página abre siempre con dengue; la otra se pide después, como con el botón "Procesar".
        var dengue = await RecibirAsync(ws, abrir: true, limite.Token);
        await EnviarAsync(ws, 2, "update", new() { ["tab-sel_enf"] = "LEPTOSPIROSIS" }, limite.Token);
        await EnviarAsync(ws, 3, "update", new() { ["tab-run:shiny.action"] = 1 }, limite.Token);
        var lepto = await RecibirAsync(ws, abrir: false, limite.Token);
        await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, limite.Token);

        var ahora = reloj.GetUtcNow();
        return [LectorSalaDiaria.Leer("dengue", dengue, ahora), LectorSalaDiaria.Leer("leptospirosis", lepto, ahora)];
    }

    /// <summary>Junta las salidas hasta tener todas.</summary>
    private async Task<IReadOnlyDictionary<string, JsonElement>> RecibirAsync(ClientWebSocket ws, bool abrir, CancellationToken ct)
    {
        var valores = new Dictionary<string, JsonElement>();
        while (!LectorSalaDiaria.Salidas.All(valores.ContainsKey))
        {
            var trama = await LeerTramaAsync(ws, ct);
            if (trama == "o" && abrir) await AbrirAsync(ws, ct);
            if (trama is not ['a', ..]) continue; // "h" es un latido.
            foreach (var mensaje in JsonSerializer.Deserialize<string[]>(trama.AsSpan(1))!)
            {
                var i = mensaje.IndexOf("|m|", StringComparison.Ordinal);
                if (i < 0) continue;
                using var json = JsonDocument.Parse(mensaje.AsMemory(i + 3));
                if (!json.RootElement.TryGetProperty("values", out var v) || v.ValueKind != JsonValueKind.Object) continue;
                foreach (var p in v.EnumerateObject()) valores[p.Name] = p.Value.Clone();
            }
        }
        return valores;
    }

    private static async Task<string> LeerTramaAsync(ClientWebSocket ws, CancellationToken ct)
    {
        using var datos = new MemoryStream();
        var bufer = new byte[16 * 1024];
        while (true)
        {
            var r = await ws.ReceiveAsync(bufer, ct);
            if (r.MessageType == WebSocketMessageType.Close) throw new WebSocketException("La página cerró la conexión.");
            datos.Write(bufer, 0, r.Count);
            if (datos.Length > MaximoBytes) throw new InvalidDataException("Respuesta demasiado grande.");
            if (r.EndOfMessage) return Encoding.UTF8.GetString(datos.GetBuffer(), 0, (int)datos.Length);
        }
    }

    private async Task AbrirAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var estado = new Dictionary<string, object>
        {
            ["tab-sel_enf"] = "DENGUE", ["tab-run:shiny.action"] = 0,
            ["tab-tabs_main"] = "Indicadores", ["tab-pills_indicadores"] = "Por distrito", ["tab-pills_matrices"] = "casos_sem",
            ["tab-sel_ambito"] = "DEP", ["tab-sel_dep"] = "TODOS", ["tab-sel_prov"] = "TODAS", ["tab-sel_dist"] = "TODOS",
            ["tab-tend_modo"] = "SEMANAL", ["tab-edad_tipo"] = "CASOS",
            [".clientdata_pixelratio"] = 1, [".clientdata_url_protocol"] = "https:", [".clientdata_url_hostname"] = direccion.Host,
            [".clientdata_url_port"] = "", [".clientdata_url_pathname"] = direccion.AbsolutePath, [".clientdata_url_search"] = "",
            [".clientdata_url_hash_initial"] = "", [".clientdata_url_hash"] = "", [".clientdata_singletons"] = ""
        };
        foreach (var s in LectorSalaDiaria.Salidas) estado[$".clientdata_output_{s}_hidden"] = false;
        await EnviarTextoAsync(ws, "0#0|o|", ct);
        await EnviarAsync(ws, 1, "init", estado, ct);
    }

    private static Task EnviarAsync(ClientWebSocket ws, int numero, string metodo, Dictionary<string, object> data, CancellationToken ct) =>
        EnviarTextoAsync(ws, $"{numero:X}#0|m|{JsonSerializer.Serialize(new { method = metodo, data })}", ct);

    private static Task EnviarTextoAsync(ClientWebSocket ws, string mensaje, CancellationToken ct) =>
        ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new[] { mensaje }), WebSocketMessageType.Text, true, ct);

    private static string Azar() => RandomNumberGenerator.GetHexString(16, lowercase: true);
}
