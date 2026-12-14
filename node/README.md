# wozapi (Node.js en TypeScript)

Client voor de [WOZ API van woz-api.nl](https://woz-api.nl): de WOZ-waarde, BAG-adresgegevens
en kadastrale percelen van elk Nederlands adres in 1 JSON-response. Geen afhankelijkheden,
gebruikt de ingebouwde fetch van Node 18 en hoger. Typedefinities meegeleverd.

## Installeren

```bash
npm install wozapi
```

## Gebruik

```javascript
import { WozApi, WozApiError } from 'wozapi';

const client = new WozApi('jouw-api-key');

try {
  const adres = await client.adres('Spuistraat 36C, 1012 TT Amsterdam');
  for (const woz of adres.woz) {
    console.log(woz.peildatum, woz.vastgesteldeWaarde);
  }
} catch (fout) {
  // fout.code is stabiel, bijvoorbeeld 'InsufficientCredits' of 'AddressNotFound'
  if (fout instanceof WozApiError) console.error(fout.status, fout.code, fout.bericht);
  else throw fout;
}
```

Testen zonder credits: de fictieve adressen in Proefdorp (postcode 0000 AA) antwoorden altijd
gratis. `Testlaan 1` is gevonden, `2` geen_woning, `3` geen_waarde, `4A-2` heeft een huisletter en
toevoeging, en `9` geeft een 404 met code `AddressNotFound`.

```javascript
await client.adres('Testlaan 1, 0000 AA Proefdorp');
```

Perceelgrenzen als GeoJSON meesturen:

```javascript
const adres = await client.adres('Spuistraat 36C, 1012 TT Amsterdam', { geometrie: true });
```

Zoeken op BAG-identificatie:

```javascript
await client.nummeraanduiding('0363200000218908');
await client.adresseerbaarObject('0363010000740855');
```

Creditsaldo opvragen:

```javascript
console.log(await client.credits());
```

## Wat kost het

Een gratis account geeft 100 credits. 1 credit is 1 uniek adres, en hetzelfde adres binnen
7 dagen opnieuw opvragen kost geen extra credit. De prijs per credit loopt van EUR 0,59 tot
EUR 0,30 excl. btw, afhankelijk van hoeveel je in een keer koopt; zie [de prijzen](https://woz-api.nl/woz-api-prijs).

## Documentatie

- API-referentie: [woz-api.nl/swagger](https://woz-api.nl/swagger/index.html)
- Uitleg en achtergrond: [woz-api.nl/artikelen](https://woz-api.nl/artikelen)
- WOZ-waarden per regio: [woz-api.nl/woz-waarde-ontwikkeling](https://woz-api.nl/woz-waarde-ontwikkeling)

## Licentie

MIT

## Wat het kost

EUR 0,59 per credit bij 100 credits, aflopend tot EUR 0,35 bij 1.000 credits, en EUR 0,32 en EUR 0,30
in bundels van 2.500 en 5.000 credits, excl. btw. Geen
abonnement en geen minimale afname, dus een maand zonder opvragingen kost niets. 1 credit is 1
uniek adres; hetzelfde adres binnen 7 dagen opnieuw opvragen kost geen extra credit. Een gratis
account geeft 100 credits. De staffel staat op [woz-api.nl/woz-api-prijs](https://woz-api.nl/woz-api-prijs).
