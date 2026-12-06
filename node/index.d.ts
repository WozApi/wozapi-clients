/** Typedefinities voor de WozApi-client. De API levert Nederlandse veldnamen; die laten we
 *  ongewijzigd zodat de Swagger-documentatie een op een aansluit. */

export interface WozApiOpties {
  /** Alleen aanpassen voor een testomgeving. */
  basisUrl?: string;
  /** Afbreken na dit aantal milliseconden. Standaard 30000. */
  timeoutMs?: number;
}

export interface OpvraagOpties {
  /** Perceelgrenzen als GeoJSON meesturen. Standaard uit: het maakt de respons fors groter. */
  geometrie?: boolean;
}

export declare class WozApiError extends Error {
  /** HTTP-status; 0 bij een netwerkfout of time-out. */
  readonly status: number;
  /** De melding van de server, bedoeld voor mensen. */
  readonly bericht: string;
  /** De ruwe foutrespons. */
  readonly body?: string;
  /** Stabiele foutcode, bijvoorbeeld "InsufficientCredits". Match hierop, niet op de tekst. */
  readonly code: string | null;
  /** Extra toelichting: tekst, een object (bijvoorbeeld met een opwaardeerlink) of null. */
  readonly detail: unknown;
  constructor(status: number, bericht: string, body?: string, code?: string | null, detail?: unknown);
}

export declare class WozApi {
  constructor(apiKey: string, opties?: WozApiOpties);

  /** Zoekt op een vrij ingevoerd adres, bijvoorbeeld "Spuistraat 36C, 1012 TT Amsterdam". */
  adres(adres: string, opties?: OpvraagOpties): Promise<Record<string, unknown>>;

  /** Zoekt op een BAG-nummeraanduiding-id. */
  nummeraanduiding(id: string, opties?: OpvraagOpties): Promise<Record<string, unknown>>;

  /** Zoekt op een BAG-adresseerbaarobject-id. */
  adresseerbaarObject(id: string, opties?: OpvraagOpties): Promise<Record<string, unknown>>;

  /** Het resterende creditsaldo van deze sleutel. */
  credits(): Promise<Record<string, unknown>>;
}

export default WozApi;
