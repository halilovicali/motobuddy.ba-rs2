# Sistem preporuke za motobuddy.ba

Odobrena prijava opisuje faktorizaciju matrice pomoću ML.NET-a. Model predviđa interesovanje vozača za javnu rutu. Preporuka za grupnu vožnju koristi predikciju za rutu te vožnje.

## Evidentiranje i priprema podataka

Backend trajno bilježi ocjene, favorite, reakcije, potvrđeno učešće, recenzije nakon vožnje i odgovor **Not interested**. U trening ulaze vidljive javne rute aktivnih autora i interakcije aktivnih vozača. Blokiranje autora ili vozača isključuje njihov par iz treninga. Učešće i potvrđena recenzija koriste se nakon završetka vožnje.

| Signal | Vrijednost | Težina |
| --- | --- | --- |
| Ocjena rute | 1–5 zvjezdica | 4 |
| Dodavanje u favorite | 4 | 1 |
| Reakcija na rutu ili vožnju | 4 | 1 |
| Potvrđeno učešće u završenoj vožnji | 5 | 3 |
| Potvrđena recenzija nakon vožnje | 1–5 zvjezdica | 5 |
| Odbijena preporuka rute | 1 | 5 |
| Odbijena preporuka vožnje | 1 | 1 |

Za svaki par vozač–ruta računa se ponderisani prosjek vrijednosti. Taj prosjek je ciljna vrijednost ML.NET treninga na skali od 1 do 5. Rangiranje kandidata s predikcijom koristi rezultat modela.

## Trening i evaluacija

Administrator u desktop aplikaciji otvara **Recommendations** i bira **Train a new model**. API evidentira zahtjev i šalje ID verzije preko RabbitMQ-a. Zaseban worker preuzima zahtjev, priprema podatke, trenira model i sprema rezultate u bazu. Nova verzija prolazi kroz stanja `Queued`, `Running`, pa `Validated` ili `Failed`.

Deterministički odabir odvaja približno 20% parova za evaluaciju kad podaci to dozvoljavaju. Svaki vozač i svaka ruta iz evaluacije ostaju zastupljeni u treningu. Dashboard prikazuje broj interakcija, broj parova za trening i evaluaciju, RMSE, MAE i baseline RMSE. Baseline predviđa prosjek ciljne vrijednosti iz treninga. Ako nema dovoljno preklapanja za evaluaciju, verzija ne može postati aktivna. Kada evaluacija uspije, model za serviranje trenira se na svim prihvatljivim parovima.

Administrator aktivira validiranu verziju s potpunim metrikama. Dugme za aktiviranje ranije validirane verzije omogućava povratak na prethodni model. Verzija koja je trenutno aktivna ostaje u upotrebi tokom treninga.

## Prikaz preporuka

Sistem prvo filtrira vidljivost, privatne rute, blokiranje, odbijene preporuke i već korišten sadržaj. Preporuke vožnji prikazuju samo dostupne buduće vožnje s otvorenim mjestima. Kada model nema podatke o vozaču ili ruti, redoslijed se zasniva na javnim ocjenama, favoritima i svježini rute. Aplikacija prikazuje objašnjenje koje odgovara načinu rangiranja. Dugme **Not interested** evidentira povratnu informaciju i uklanja odbijeni sadržaj iz narednih preporuka.

Model i priprema podataka nalaze se u [RecommendationTraining.cs](src/Motobuddy.Services/Recommendations/RecommendationTraining.cs), [MatrixModel.cs](src/Motobuddy.Services/Recommendations/MatrixModel.cs) i [RecommendationService.cs](src/Motobuddy.Services/Recommendations/RecommendationService.cs).
