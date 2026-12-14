/**
 * WozApi: WOZ-waarde, BAG-adresgegevens en kadastrale percelen van elk Nederlands adres.
 *
 * Dunne wrapper rond https://woz-api.nl zonder externe afhankelijkheden: gebruikt de
 * ingebouwde fetch van Node 18 en hoger, zodat er geen dependency-discussie ontstaat.
 *
 * Snel starten:
 *
 *   import { WozApi } from 'wozapi';
 *
 *   const client = new WozApi('jouw-api-key');
 *   const adres = await client.adres('Spuistraat 36C, 1012 TT Amsterdam');
 *   console.log(adres.woz[0].vastgesteldeWaarde);
 *
 * Een gratis account op https://woz-api.nl geeft 100 credits. 1 credit is 1 uniek adres;
 * hetzelfde adres binnen 7 dagen opnieuw opvragen kost geen extra credit.
 */

const VERSIE = '1.1.0';
const STANDAARD_BASIS_URL = 'https://woz-api.nl';

/**
 * Fout van de WOZ API.
 *
 * `code` is de stabiele foutcode (bijvoorbeeld 'InsufficientCredits' of 'NonResidential'):
 * match daarop, niet op de tekst in `bericht`. `detail` is extra toelichting van de server,
 * soms een object met bijvoorbeeld de link om op te waarderen.
 */
export class WozApiError extends Error {
  constructor(status, bericht, body, code = null, detail = null) {
    super(`WozApi ${status}: ${bericht}`);
    this.name = 'WozApiError';
    this.status = status;
    this.bericht = bericht;
    this.body = body;
    this.code = code;
    this.detail = detail;
  }
}

export class WozApi {
  /**
   * @param {string} apiKey sleutel uit https://woz-api.nl/ApiKeys
   * @param {{ basisUrl?: string, timeoutMs?: number }} [opties]
   */
  constructor(apiKey, opties = {}) {
    if (!apiKey || !String(apiKey).trim()) {
      throw new Error('apiKey is verplicht; maak er een aan op https://woz-api.nl/ApiKeys');
    }
    this.apiKey = String(apiKey).trim();
    this.basisUrl = (opties.basisUrl || STANDAARD_BASIS_URL).replace(/\/+$/, '');
    this.timeoutMs = opties.timeoutMs ?? 30000;
  }

  /**
   * Zoekt op een vrij ingevoerd adres.
   * @param {string} adres bijvoorbeeld 'Spuistraat 36C, 1012 TT Amsterdam'
   * @param {{ geometrie?: boolean }} [opties] geometrie voegt perceelgrenzen als GeoJSON toe
   */
  adres(adres, opties = {}) {
    return this.#get('/Api/Adres', { adres, geometrie: opties.geometrie });
  }

  /** Zoekt op een BAG-nummeraanduiding-id. */
  nummeraanduiding(id, opties = {}) {
    return this.#get(`/Api/Nummeraanduiding/${encodeURIComponent(id)}`, { geometrie: opties.geometrie });
  }

  /** Zoekt op een BAG-adresseerbaarobject-id. */
  adresseerbaarObject(id, opties = {}) {
    return this.#get(`/Api/AdresseerbaarObject/${encodeURIComponent(id)}`, { geometrie: opties.geometrie });
  }

  /** Het resterende creditsaldo van deze sleutel. */
  credits() {
    return this.#get('/Api/Credits', {});
  }

  async #get(pad, parameters) {
    const query = new URLSearchParams();
    for (const [sleutel, waarde] of Object.entries(parameters)) {
      if (waarde === undefined || waarde === null) continue;
      query.set(sleutel, typeof waarde === 'boolean' ? String(waarde) : String(waarde));
    }

    const url = query.toString()
      ? `${this.basisUrl}${pad}?${query}`
      : `${this.basisUrl}${pad}`;

    // AbortController en niet de fetch-timeout-optie: die laatste bestaat niet overal.
    const stopper = new AbortController();
    const timer = setTimeout(() => stopper.abort(), this.timeoutMs);

    let antwoord;
    try {
      antwoord = await fetch(url, {
        headers: {
          'X-Api-Key': this.apiKey,
          Accept: 'application/json',
          'User-Agent': `wozapi-node/${VERSIE}`
        },
        signal: stopper.signal
      });
    } catch (fout) {
      clearTimeout(timer);
      if (fout.name === 'AbortError') {
        throw new WozApiError(0, `time-out na ${this.timeoutMs} ms`);
      }
      throw new WozApiError(0, `netwerkfout: ${fout.message}`);
    }
    clearTimeout(timer);

    const tekst = await antwoord.text();
    if (!antwoord.ok) {
      const { bericht, code, detail } = ontleed(tekst, antwoord.statusText);
      throw new WozApiError(antwoord.status, bericht, tekst, code, detail);
    }

    return tekst ? JSON.parse(tekst) : null;
  }
}

/**
 * Haalt melding, code en detail uit een JSON-foutbody; valt terug op de HTTP-statustekst.
 * De API zet de melding in "fout". Tot versie 1.1.0 las deze client dat veld niet en toonde hij
 * bij elke fout alleen de statustekst.
 */
function ontleed(body, standaard) {
  let data;
  try {
    data = JSON.parse(body);
  } catch {
    return { bericht: standaard, code: null, detail: null };
  }
  if (!data || typeof data !== 'object') return { bericht: standaard, code: null, detail: null };
  const code = typeof data.code === 'string' ? data.code : null;
  const detail = data.detail ?? null;
  for (const sleutel of ['fout', 'message', 'error', 'title']) {
    if (typeof data[sleutel] === 'string' && data[sleutel].trim()) {
      return { bericht: data[sleutel], code, detail };
    }
  }
  if (typeof detail === 'string' && detail.trim()) return { bericht: detail, code, detail };
  return { bericht: standaard, code, detail };
}

export default WozApi;
