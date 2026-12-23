# Njord — Lancer un backtest : demande et résultats

| | |
|---|---|
| **Objet** | Décrire un backtest, le lancer (ligne de commande ou bus) et lire ses résultats |
| **Références** | [02-architecture.md](02-architecture.md) §5.1 (moteur), [04-protocole-bus.md](04-protocole-bus.md) §13 (messages) |

## 1. Lancer

```shell
Njord.Host run-backtest mon-backtest.json
```

Le Host lui-même ne démarre pas ; le calcul a lieu dans un Worker. La commande affiche la progression, puis les chiffres clés et le dossier des résultats, ou ce qui a empêché le backtest. Code de sortie : 0 réussi, 1 non terminé, 2 mal utilisé. Sur le bus, `RunBacktest` porte le **même texte JSON**.

L'historique, les instruments et les opérations sur titres doivent déjà être dans le dossier de données. Rien n'est téléchargé : l'historique manquant est listé et reste à charger.

## 2. Demande

```json
{
  // Les commentaires sont permis.
  "name": "Référence Apple",
  "agent": "buy-and-hold",
  "parameters": { "invested": "0.95" },
  "firstDay": "2025-01-01",
  "lastDay": "2025-12-31",
  "initialCash": 100000,
  "currency": "USD",
  "source": "MASSIVE",
  "instruments": [
    {
      "symbol": "EQ:AAPL.US",
      "prices": "bars-1d",
      "commission": { "perUnit": 0.005, "minimum": 1 }
    }
  ],
  "fills": { "limitRule": "TradedThrough", "slippageTicks": 1 }
}
```

Un réglage mal orthographié est refusé, jamais ignoré.

| Réglage | Obligatoire | Sens |
|---|---|---|
| `name` | non | Nom donné par l'utilisateur, gardé dans le manifeste |
| `agent`, `parameters` | `agent` | Ce qui négocie, et ses paramètres (textes). Seul agent livré avant le scripting : `buy-and-hold`, qui achète actions et ETF à parts égales et les garde ; `invested` est la part investie (0,95 par défaut) |
| `firstDay`, `lastDay` | oui | Jours UTC, inclus ; le dernier doit être terminé |
| `asOf` | non | Date de connaissance des données, maintenant par défaut. Reprendre celle d'un ancien manifeste rejoue les mêmes données (`BT-08`) |
| `initialCash`, `currency` | oui | Liquidités de départ, et devise des résultats |
| `source` | si un instrument n'en donne pas | Source des données |
| `instruments` | oui | Voir ci-dessous |
| `fills` | non | `limitRule`, `slippageTicks`, `slippageRate`, `maxVolumeShare` |
| `orderDelay` | non | Délai d'un ordre jusqu'au marché, ex. `"00:00:00.050"` |
| `derivatives` | non | `exerciseThreshold`, `feePerContract`, `assignsBeforeDividends` |

Pour chaque instrument :

| Réglage | Obligatoire | Sens |
|---|---|---|
| `symbol` | oui | Symbole Njord. Il est cherché au dernier jour, puis au premier, puis à l'échéance d'une option ou un mois avant la livraison d'un future |
| `symbolDay` | non | Jour où le symbole désigne l'instrument, si cette recherche ne suffit pas |
| `prices` | oui | Données qui exécutent les ordres et valorisent la position : `trades`, `quotes`, `bars-1m`, `bars-1d`… |
| `watched` | non | Données que voit l'agent ; celles de `prices` par défaut, `[]` pour aucune |
| `source` | non | Source de cet instrument |
| `commission` | oui | Barème : `perOrder`, `perUnit`, `rate`, `minimum`, `purchaseTaxRate`, `saleTaxRate`. `{}` = gratuit, à écrire explicitement |

Un instrument qui n'existe qu'une partie de la période (option échue, titre récemment coté) n'a besoin d'historique que pour ces jours.

## 3. Résultats

Dossier `runs/<id>/` des données, jamais remplacé : `equity.parquet` (valeur par jour), `trades.json`, `positions.json`, `journal.jsonl`, `statistics.json` et `manifest.json`, écrit en dernier. Un dossier sans manifeste est inachevé.

## 4. Configuration du Host

Section `Njord:Backtest` : `MaximumWorkers`, nombre de backtests simultanés demandés par le bus (la moitié des processeurs par défaut ; les suivants attendent), et `WorkerPath`, chemin du Worker (`worker/` à côté du Host par défaut).
