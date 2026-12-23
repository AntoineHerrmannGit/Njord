# Njord — Écrire une stratégie

| | |
|---|---|
| **Objet** | Le contrat d'une stratégie C# : événements, ordres, paramètres, règles |
| **Références** | [01-cadrage-business.md](01-cadrage-business.md) `STRAT-01` à `07`, [02-architecture.md](02-architecture.md) §10 |
| **État** | Contrat livré (étape 13a). À venir : indicateurs (13b), briques (13c), compilation à chaud (13d), bibliothèque et versions (13e), exécution en backtest (étape 14) |

## 1. Exemple

```csharp
public sealed class Dip : Strategy
{
    [Parameter(Description = "Action négociée.")]
    public required NjordSymbol Symbol { get; init; }

    [Parameter(Description = "Prix d'achat maximal.", Minimum = 0.01)]
    public Price Entry { get; init; } = Price.FromDecimal(100m);

    private StrategyInstrument _share = null!;

    protected override void OnStarted()
        => _share = InstrumentOf(Symbol);

    protected override void OnBar(in Bar bar)
    {
        if (bar.Instrument == _share.Id && PositionOn(_share.Id).IsFlat && bar.Close <= Entry)
        {
            Log($"Achat à {bar.Close}.");
            Buy(_share.Id, Quantity.FromDecimal(100m));
        }
    }
}
```

## 2. Événements

Une stratégie hérite de `Strategy` et ne redéfinit que ce qui lui sert. Un seul événement à la fois ; elle ne voit rien qui n'était pas connu à cet instant.

| Méthode | Quand |
|---|---|
| `OnStarted` | Début ; aucun prix n'est encore connu. Y préparer la stratégie, pas dans le constructeur |
| `OnBar`, `OnQuote`, `OnTrade` | Une barre se termine, une quote ou un trade est reçu |
| `OnSessionOpened`, `OnSessionClosed` | Un marché ouvre ou ferme, avec les instruments concernés |
| `OnOrderEvent` | Un de ses ordres est accepté, exécuté, refusé… Un refus immédiat est annoncé avant le retour de la méthode d'envoi |
| `OnDerivativeEvent` | Un dérivé détenu expire, est exercé ou assigné |
| `OnCorporateAction` | Split, dividende… Les prix ne sont jamais ajustés |
| `OnStopped` | Fin, même après une erreur : y fermer fichiers, connexions et threads. Aucun ordre possible |

## 3. Lire et agir

- **Lire** : `Clock`, `Instruments`, `InstrumentOf(symbole)`, `PositionOn`, `LastPriceOf`, `Portfolio` (liquidités, positions, valeur totale). `TotalValue` est vide quand un prix ou un taux de change manque.
- **Ordres** : `Buy`, `Sell`, `BuyLimit`, `SellLimit`, `BuyStop`, `SellStop`, `ClosePosition`, `Amend`, `Cancel`, `CancelAll`, `Submit` pour les autres cas. Par défaut, un ordre dure **la journée de cotation** (la suivante si le marché est fermé).
- **Dérivés** : `Exercise`, `Roll`.
- **Grille** : `RoundDown`, `RoundUp` et `RoundToLots` de `StrategyInstrument` ; un prix ou une quantité hors grille est refusé.
- **Écrire** : `Log` et `Warn`, à destination de l'utilisateur.
- **Nombres** : `Price` et `Quantity` pour les données et les ordres, `double` pour les calculs, conversion explicite (`ToDouble`, `FromDouble`).

L'état d'une stratégie est dans ses champs. Sa sauvegarde pour reprendre après un arrêt viendra avec le live.

## 4. Paramètres

Une propriété publique `{ get; init; }` marquée `[Parameter]`. Sa valeur initiale est la valeur par défaut ; `required` oblige à la donner. `Minimum` et `Maximum` bornent un nombre. Dans une demande, son nom commence par une minuscule (`Fast` → `fast`) et sa valeur est un texte, avec le point décimal.

Types : `int`, `long`, `double`, `decimal`, `bool`, `string`, énumérations, `TimeSpan`, `Price`, `Quantity`, `NjordSymbol`.

`CheckParameters` signale une incohérence entre paramètres (moyenne rapide plus lente que la lente). Toutes les erreurs sont données ensemble, avant le départ.

## 5. Règles

| Sujet | Règle |
|---|---|
| Horloge du système | **Interdite** : utiliser `Clock`. Le contrôle à la compilation viendra avec la 13d |
| Fichiers, réseau | Permis. **L'auteur répond de la reproductibilité** : une donnée externe peut changer sans que la version de la stratégie change |
| Threads | Permis pour calculer. Les ordres ne partent que pendant un événement, sur son thread ; ailleurs, ils lèvent une erreur. Un résultat calculé à côté s'attend, ou s'utilise à un événement suivant |
| Session | Une stratégie sert une seule session ; une nouvelle est créée à chaque fois |
