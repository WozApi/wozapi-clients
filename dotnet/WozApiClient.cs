using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace WozApi.Client;

/// <summary>
/// Client voor de WOZ API van woz-api.nl: WOZ-waarde, BAG-adresgegevens en kadastrale percelen
/// van elk Nederlands adres via 1 endpoint.
///
/// Bewust dun en zonder afhankelijkheden buiten de BCL, en bewust met een meegegeven
/// HttpClient: een eigen HttpClient per instantie is de klassieke bron van socket-uitputting
/// in langlopende processen. Gebruik IHttpClientFactory in ASP.NET.
///
/// Snel starten:
/// <code>
/// var client = new WozApiClient(httpClient, "jouw-api-key");
/// using var adres = await client.AdresAsync("Spuistraat 36C, 1012 TT Amsterdam");
/// // woz staat oplopend, dus [0] is de OUDSTE peildatum. Gebruik huidigeWaarde voor de actuele.
/// var waarde = adres.RootElement.GetProperty("huidigeWaarde").GetProperty("vastgesteldeWaarde");
/// </code>
/// </summary>
public sealed class WozApiClient
{
  private const string Versie = "1.1.0";
  private const string StandaardBasisUrl = "https://woz-api.nl";

  private readonly HttpClient _http;
  private readonly string _apiKey;
  private readonly string _basisUrl;

  /// <param name="http">Bij voorkeur uit IHttpClientFactory.</param>
  /// <param name="apiKey">Sleutel uit https://woz-api.nl/ApiKeys.</param>
  /// <param name="basisUrl">Alleen aanpassen voor een testomgeving.</param>
  public WozApiClient(HttpClient http, string apiKey, string basisUrl = StandaardBasisUrl)
  {
    _http = http ?? throw new ArgumentNullException(nameof(http));
    if (string.IsNullOrWhiteSpace(apiKey))
      throw new ArgumentException("apiKey is verplicht; maak er een aan op https://woz-api.nl/ApiKeys", nameof(apiKey));

    _apiKey = apiKey.Trim();
    _basisUrl = basisUrl.TrimEnd('/');
  }

  /// <summary>Zoekt op een vrij ingevoerd adres, bijvoorbeeld "Spuistraat 36C, 1012 TT Amsterdam".</summary>
  /// <param name="geometrie">Perceelgrenzen als GeoJSON meesturen. Standaard uit: dat maakt de respons fors groter.</param>
  public Task<JsonDocument> AdresAsync(string adres, bool geometrie = false, CancellationToken ct = default)
    => GetAsync("/Api/Adres", new Dictionary<string, string?>
    {
      ["adres"] = adres,
      ["geometrie"] = Bool(geometrie)
    }, ct);

  /// <summary>Zoekt op een BAG-nummeraanduiding-id.</summary>
  public Task<JsonDocument> NummeraanduidingAsync(string id, bool geometrie = false, CancellationToken ct = default)
    => GetAsync($"/Api/Nummeraanduiding/{Uri.EscapeDataString(id)}", new Dictionary<string, string?>
    {
      ["geometrie"] = Bool(geometrie)
    }, ct);

  /// <summary>Zoekt op een BAG-adresseerbaarobject-id.</summary>
  public Task<JsonDocument> AdresseerbaarObjectAsync(string id, bool geometrie = false, CancellationToken ct = default)
    => GetAsync($"/Api/AdresseerbaarObject/{Uri.EscapeDataString(id)}", new Dictionary<string, string?>
    {
      ["geometrie"] = Bool(geometrie)
    }, ct);

  /// <summary>Het resterende creditsaldo van deze sleutel.</summary>
  public Task<JsonDocument> CreditsAsync(CancellationToken ct = default)
    => GetAsync("/Api/Credits", new Dictionary<string, string?>(), ct);

  // Altijd invariant: "true"/"false" en niet een cultuurafhankelijke variant.
  private static string Bool(bool waarde) => waarde ? "true" : "false";

  private async Task<JsonDocument> GetAsync(string pad, Dictionary<string, string?> parameters, CancellationToken ct)
  {
    var query = string.Join("&", parameters
      .Where(p => !string.IsNullOrEmpty(p.Value))
      .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value!)}"));

    var url = string.IsNullOrEmpty(query)
      ? $"{_basisUrl}{pad}"
      : $"{_basisUrl}{pad}?{query}";

    using var verzoek = new HttpRequestMessage(HttpMethod.Get, url);
    verzoek.Headers.Add("X-Api-Key", _apiKey);
    verzoek.Headers.Add("Accept", "application/json");
    verzoek.Headers.Add("User-Agent", $"wozapi-dotnet/{Versie}");

    using var antwoord = await _http.SendAsync(verzoek, ct).ConfigureAwait(false);
    var body = await antwoord.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

    if (!antwoord.IsSuccessStatusCode)
    {
      var (bericht, code, detail) = Ontleed(body, antwoord.ReasonPhrase);
      throw new WozApiException((int)antwoord.StatusCode, bericht, body, code, detail);
    }

    return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "null" : body);
  }

  /// <summary>
  /// Haalt melding, code en detail uit een JSON-foutbody; valt terug op de HTTP-reden. De API zet
  /// de melding in "fout"; tot versie 1.1.0 las deze client dat veld niet.
  /// </summary>
  private static (string Bericht, string? Code, JsonElement? Detail) Ontleed(string body, string? standaard)
  {
    var terugval = standaard ?? "onbekende fout";
    if (string.IsNullOrWhiteSpace(body))
    {
      return (terugval, null, null);
    }

    try
    {
      using var doc = JsonDocument.Parse(body);
      var root = doc.RootElement;
      if (root.ValueKind != JsonValueKind.Object)
      {
        return (terugval, null, null);
      }

      string? code = root.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
      JsonElement? detail = root.TryGetProperty("detail", out var d) && d.ValueKind != JsonValueKind.Null ? d.Clone() : null;

      foreach (var sleutel in new[] { "fout", "message", "error", "title" })
      {
        if (root.TryGetProperty(sleutel, out var el) && el.ValueKind == JsonValueKind.String)
        {
          var waarde = el.GetString();
          if (!string.IsNullOrWhiteSpace(waarde)) return (waarde!, code, detail);
        }
      }

      if (detail is { ValueKind: JsonValueKind.String } tekst && !string.IsNullOrWhiteSpace(tekst.GetString()))
      {
        return (tekst.GetString()!, code, detail);
      }

      return (terugval, code, detail);
    }
    catch (JsonException)
    {
      // Geen JSON; dan is de HTTP-reden het beste dat we hebben.
      return (terugval, null, null);
    }
  }
}

/// <summary>Fout van de WOZ API, met de HTTP-status, de servermelding, de foutcode en de toelichting.</summary>
public sealed class WozApiException : Exception
{
  public WozApiException(int status, string bericht, string? body = null, string? code = null, JsonElement? detail = null)
    : base(string.Format(CultureInfo.InvariantCulture, "WozApi {0}: {1}", status, bericht))
  {
    Status = status;
    Bericht = bericht;
    Body = body;
    Code = code;
    Detail = detail;
  }

  /// <summary>De HTTP-status.</summary>
  public int Status { get; }

  /// <summary>De melding van de server, bedoeld voor mensen.</summary>
  public string Bericht { get; }

  /// <summary>De ruwe foutrespons.</summary>
  public string? Body { get; }

  /// <summary>Stabiele foutcode, bijvoorbeeld "InsufficientCredits". Match hierop, niet op de tekst.</summary>
  public string? Code { get; }

  /// <summary>Extra toelichting: tekst of een object, bijvoorbeeld met de link om op te waarderen.</summary>
  public JsonElement? Detail { get; }
}
