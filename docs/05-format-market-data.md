# Njord — Format des fichiers de market data

| | |
|---|---|
| **Statut** | Version 1 (21/12/2026) : schéma Parquet des transactions, cotations et barres, métadonnées, règles d'évolution ; bibliothèque et réglages choisis sur mesure (§6) ; arborescence et nommage des fichiers, déplacement du dossier (§7). |
| **Entrées** | [02-architecture.md](02-architecture.md) §7.1 et `ADR-006` |
| **Lecteurs** | Développeurs du store de market data, et toute personne qui lit l'historique hors de Njord (Python, R, DuckDB…) |

Ce document décrit les fichiers de l'historique local. Il suffit pour les lire depuis n'importe quel langage, sans lire le code C#.

---

## 1. Principes

- **Parquet standard.** Un fichier est un fichier Parquet ordinaire, lisible par toute bibliothèque Parquet (pyarrow, pandas, polars, DuckDB, Spark, Arrow C++/Java/Rust…), sans extension propre à Njord.
- **Auto-descriptif.** Le schéma et les métadonnées sont dans le fichier. Un fichier se comprend seul : on sait sans autre source de quelle série, de quel jour et de quelle provenance il vient.
- **Indépendant des classes C#.** Le schéma de fichier est un contrat versionné, distinct du modèle. Un codec fait le lien entre les deux : changer une classe ne change pas les fichiers, et un changement de fichier est une décision écrite ici.
- **Types logiques standards.** Prix et quantités en décimaux exacts, horodatages en nanosecondes UTC : un lecteur extérieur obtient les bonnes valeurs sans facteur d'échelle à deviner.

---

## 2. Un fichier

- **Un fichier = une version d'un jour UTC d'une série** (instrument, type de donnée, source). Ses lignes sont triées par instant de l'événement (heure de la place, ou début de la barre), toutes dans ce jour.
- **Un jour sans événement** a un fichier sans ligne : il prouve que le jour est couvert et vide.
- L'arborescence et le nommage, qui servent de catalogue, sont décrits au §7.

---

## 3. Colonnes

Toutes les colonnes sont obligatoires (`REQUIRED`) sauf mention contraire. Les noms sont en minuscules, séparés par `_`.

### 3.1 Types communs

| Type Njord | Type physique | Type logique Parquet | Remarque |
|---|---|---|---|
| `Timestamp` | `INT64` | `TIMESTAMP(isAdjustedToUTC=true, unit=NANOS)` | Nanosecondes depuis l'époque Unix, UTC |
| `Price` | `INT64` | `DECIMAL(precision=18, scale=9)` | La valeur brute de `Price` telle quelle. Plage : ± 999 999 999,999 999 999 |
| `Quantity` | `INT64` | `DECIMAL(precision=18, scale=6)` | La valeur brute de `Quantity` telle quelle. Plage : ± 999 999 999 999,999 999 |
| `InstrumentId` | `INT32` | `INT(32, signed)` | Identifiant interne de Njord |

Un prix ou une quantité hors de la plage d'un `DECIMAL` de précision 18 n'est pas enregistrable : l'écriture échoue (bug ou donnée aberrante, jamais une troncature silencieuse).

### 3.2 Transactions (`trades`)

| Colonne | Type | Contenu |
|---|---|---|
| `instrument_id` | `InstrumentId` | L'instrument de la série (le même sur toutes les lignes) |
| `exchange_time` | `Timestamp` | Heure de la transaction à la place |
| `receive_time` | `Timestamp` | Heure de réception (par Njord, ou par le fournisseur pour l'historique) |
| `price` | `Price` | Prix |
| `size` | `Quantity` | Quantité, positive |

### 3.3 Cotations, meilleure offre et demande (`quotes`)

| Colonne | Type | Contenu |
|---|---|---|
| `instrument_id` | `InstrumentId` | L'instrument |
| `exchange_time` | `Timestamp` | Heure de la cotation à la place |
| `receive_time` | `Timestamp` | Heure de réception |
| `bid` | `Price`, **`OPTIONAL`** | Meilleur prix acheteur ; **nul** quand personne n'achète (`Price.Undefined` en C#) |
| `bid_size` | `Quantity` | Quantité au meilleur prix acheteur ; 0 si le côté est vide |
| `ask` | `Price`, **`OPTIONAL`** | Meilleur prix vendeur ; **nul** quand personne ne vend |
| `ask_size` | `Quantity` | Quantité au meilleur prix vendeur ; 0 si le côté est vide |

### 3.4 Barres (`bars-<période>`)

| Colonne | Type | Contenu |
|---|---|---|
| `instrument_id` | `InstrumentId` | L'instrument |
| `start` | `Timestamp` | Début de la barre, inclus ; la barre est connue à `start` + période |
| `open` | `Price` | Premier prix |
| `high` | `Price` | Plus haut |
| `low` | `Price` | Plus bas |
| `close` | `Price` | Dernier prix |
| `volume` | `Quantity` | Quantité échangée |

La période est dans les métadonnées (`njord.bar_period`).

---

## 4. Métadonnées du fichier

Paires clé-valeur du pied de page Parquet (`key_value_metadata`), toutes textuelles :

| Clé | Exemple | Contenu |
|---|---|---|
| `njord.schema_version` | `1` | Version du schéma de ce document |
| `njord.series` | `#1842/trades/POLYGON` | La série |
| `njord.instrument_id` | `1842` | L'instrument |
| `njord.data_type` | `trades`, `quotes`, `bars-1m` | Le type de donnée |
| `njord.bar_period` | `1m` | Pour les barres seulement |
| `njord.source` | `POLYGON` | La source |
| `njord.day` | `2026-12-14` | Le jour UTC |
| `njord.complete` | `true` | `false` tant que la source peut encore compléter le jour |
| `njord.provenance.dataset` | `stocks/trades` | Le jeu de données de la source |
| `njord.provenance.retrieved_at` | `2026-12-14T23:00:00.000000000Z` | Instant du téléchargement : date « as of » de la version |
| `njord.provenance.connector_version` | `1.0.0` | Version du connecteur |

---

## 5. Évolution du schéma

- **On n'ajoute que des colonnes.** On ne renomme jamais une colonne, on ne change jamais son type ni son sens, on ne la supprime pas.
- **À la lecture**, une colonne absente prend sa valeur par défaut (documentée avec la colonne qui l'ajoute) ; une colonne inconnue est ignorée. Les fichiers de toutes les versions se lisent donc ensemble.
- **Chaque ajout incrémente `njord.schema_version`** et est décrit ici, avec sa valeur par défaut.
- Un changement incompatible (rare) est un nouveau type de donnée, jamais une modification d'un type existant.

---

## 6. Bibliothèque et réglages

### 6.1 Décision (21/12/2026)

| Aspect | Choix | Raison |
|---|---|---|
| Bibliothèque .NET | **ParquetSharp** (Apache Arrow C++, licence Apache 2.0) | Écrit et lit les colonnes en entiers 64 bits bruts sous leur type logique : aucune conversion, **nanosecondes exactes**. 3 à 7 fois plus rapide que Parquet.Net, fichiers 2 à 4 fois plus petits. Contrepartie : une bibliothèque native livrée par le paquet (Windows, Linux, macOS ; x64 et arm64). |
| Encodage | Horodatages en `DELTA_BINARY_PACKED`, sans dictionnaire ; autres colonnes en dictionnaire (défaut) | Les horodatages croissants ne coûtent que leurs écarts ; prix, quantités et instrument ont peu de valeurs distinctes. Encodages standards, lus par tous les lecteurs. |
| Compression | **Snappy** | Lecture la plus rapide ; sur ces données l'encodage compacte déjà presque tout (Zstd ne gagne que 1 %). La compression est inscrite dans chaque fichier : la changer plus tard ne demande de relire aucun fichier existant. À re-mesurer sur les données réelles du premier fournisseur. |
| Groupes de lignes | **128 000 lignes** | Une lecture par plage écarte les groupes hors plage grâce aux statistiques de la colonne de temps : une heure de transactions se lit en 8 ms au lieu de 17 à 25 ms avec des groupes d'un million. |

Parquet.Net (100 % .NET) est écarté : ses colonnes passent par `DateTime` (résolution 100 ns), ce qui **perd les deux derniers chiffres des nanosecondes**, contraire au §3.1 ; il ignore aussi l'encodage delta pour les horodatages.

### 6.2 Mesures

Commande `Njord.Benchmarks parquet` (`--quick` pour une exécution courte, jouée par la CI ; `--keep <dossier>` pour garder des fichiers d'exemple). Poste de développement Windows, .NET 10, Release, médiane de 3 exécutions après une exécution d'échauffement. Données synthétiques réalistes d'une action liquide : 1 million de transactions et 3 millions de cotations sur une séance de 6 h 30, prix marchant au centime autour de 250, horodatages à la nanoseconde. Allocations : mémoire gérée seulement (la mémoire native d'Arrow n'est pas comptée).

| Bibliothèque | Données | Compression, groupe | Fichier (Mo) | Écriture (ms) | Lecture du jour (ms) | Lecture d'une heure (ms) | Exact |
|---|---|---|---:|---:|---:|---:|---|
| ParquetSharp | 1 M transactions | aucune, 128 000 | 7,9 | 48 | 35 | 8,9 | oui |
| ParquetSharp | 1 M transactions | Snappy, 128 000 | 7,6 | 52 | 32 | 7,7 | oui |
| ParquetSharp | 1 M transactions | Zstd, 128 000 | 7,6 | 61 | 35 | 8,7 | oui |
| ParquetSharp | 1 M transactions | Snappy, 1 000 000 | 7,7 | 52 | 30 | 18,9 | oui |
| ParquetSharp | 3 M cotations | Snappy, 128 000 | 25,6 | 227 | 124 | – | oui |
| ParquetSharp | 3 M cotations | Zstd, 128 000 | 25,5 | 314 | 209 | – | oui |
| Parquet.Net | 1 M transactions | aucune, 128 000 | 34,3 | 222 | 104 | 56 | non |
| Parquet.Net | 1 M transactions | Snappy, 128 000 | 17,0 | 180 | 105 | 63 | non |
| Parquet.Net | 1 M transactions | Zstd, 128 000 | 14,5 | 219 | 132 | 73 | non |
| Parquet.Net | 3 M cotations | Snappy, 128 000 | 58,4 | 789 | 565 | – | non |

- **Débit** : ParquetSharp écrit environ 19 millions de transactions par seconde et en relit 31 millions ; une année de 250 jours d'un instrument liquide (1 M transactions par jour) tient en 2 Go et se relit en une dizaine de secondes.
- **Lecture** : la lecture d'un jour alloue environ 150 Mo gérés pour 1 M transactions (tableaux de colonnes et tableau d'événements) ; à réduire dans le store fichiers (tampons réutilisés, lecture par groupe).
- **Données synthétiques** : plus régulières que des données réelles, elles favorisent l'encodage ; le choix de la compression sera vérifié sur les données du premier fournisseur.
- **Vérification sur données réelles** : `Njord.Benchmarks massive` charge des barres minute réelles de Massive dans un store, et `check_store.py` relit tout store avec pyarrow (schéma, métadonnées, nom de fichier, jour, ordre). L'abonnement gratuit ne donne pas de transactions : la compression des ticks sera re-mesurée avec un abonnement qui les inclut.

### 6.3 Lecture depuis Python

`benchmarks/Njord.Benchmarks/Storage/check_parquet.py <dossier>` (pyarrow) relit les fichiers d'exemple gardés par `--keep` et vérifie types, nullabilité, métadonnées, décimaux exacts, valeurs nulles des côtés vides et horodatages à la nanoseconde. Les fichiers de ParquetSharp passent tous les contrôles ; ceux de Parquet.Net échouaient sur les nanosecondes.

---

## 7. Arborescence et nommage

### 7.1 Arborescence

Sous le dossier de données, un dossier par série et par année :

```text
marketdata/<type>/<source>/<instrument>/<année>/<fichier>
marketdata/trades/POLYGON/1842/2026/2026-12-14.v20261214T230000000000000Z.complete.1000000.parquet
```

`<type>` vaut `trades`, `quotes` ou `bars-<période>` ; `<source>` est le nom de la source ; `<instrument>` est l'identifiant numérique de l'instrument.

### 7.2 Nom d'un fichier : le catalogue

Le nom décrit la version, si bien que **lister le dossier d'une série suffit à connaître sa couverture**, sans lire les fichiers ni tenir de catalogue à part (décision du 21/12/2026) :

```text
<jour>.v<connue depuis>.<complete|incomplete>.<nombre d'événements>.parquet
```

| Élément | Exemple | Sens |
|---|---|---|
| jour | `2026-12-14` | Jour UTC de la version |
| connue depuis | `v20261214T230000000000123Z` | Instant de récupération (`njord.provenance.retrieved_at`) en UTC, à la nanoseconde |
| complétude | `complete` | `incomplete` tant que la source peut encore compléter le jour |
| nombre d'événements | `1000000` | Lignes du fichier |

Un jour a autant de fichiers que de versions complètes : une correction ajoute un fichier sans effacer les précédents, ce qui permet de relire l'historique tel qu'il était connu à une date. Une version incomplète est remplacée : le fichier de la nouvelle version apparaît, puis l'ancien est effacé.

### 7.3 Écriture sûre et lecteurs concurrents

- **Un fichier apparaît entier ou pas du tout.** Il est écrit sous un nom temporaire terminé par `.writing`, dans le même dossier, vidé sur le disque, puis renommé. Le renommage est atomique : un lecteur, même dans un autre processus, ne voit jamais un fichier à moitié écrit. Un fichier `.writing` laissé par un arrêt brutal est ignoré.
- **Un fichier n'est jamais réécrit.** Une nouvelle version est un nouveau nom.
- **Arrêt entre l'apparition d'une version incomplète et l'effacement de la précédente** : seule la plus récente des versions incomplètes compte, les autres sont ignorées.
- **Lecture pendant un remplacement** : les fichiers sont ouverts de façon à pouvoir être effacés pendant la lecture (Windows comme Linux). Un lecteur qui ne trouve plus la version listée relit le dossier.
- **Un seul écrivain** : le Host. Les autres processus lisent ; ils demandent au Host, par le bus, les jours qui manquent ([04-protocole-bus.md](04-protocole-bus.md) §11).

### 7.4 Déplacer le dossier de données

`Njord.Host migrate-history --to <dossier>` copie, par le port `IMarketDataStore`, toutes les séries du dossier configuré (`Njord:Data:Folder`) vers un autre, avec chaque version et sa provenance : les noms de fichiers, donc les dates « connue depuis », sont les mêmes à l'arrivée. Les séries sont trouvées en parcourant `marketdata/<type>/<source>/<instrument>/` ; un dossier dont le nom ne désigne pas une série est ignoré. L'origine n'est que lue. Une version déjà présente dans la cible est sautée : relancer la commande complète une copie interrompue ou rattrape ce que le Host a écrit entre-temps. Une version plus ancienne que la dernière de la cible, ou incomplète alors que la cible a ce jour complet, est laissée de côté et signalée (code de sortie 1).
