# Njord — Écrire une stratégie

| | |
|---|---|
| **Objet** | Le contrat d'une stratégie C# : événements, ordres, paramètres, règles |
| **Références** | [01-cadrage-business.md](01-cadrage-business.md) `STRAT-01` à `07`, [02-architecture.md](02-architecture.md) §10 |
| **État** | Contrat (étape 13a), indicateurs (13b), briques (13c), compilation à chaud (13d), bibliothèque et versions (13e) livrés. À venir : exécution en backtest (étape 14) |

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

## 5. Indicateurs

```csharp
private Ema _trend = null!;

protected override void OnStarted()
    => _trend = Follow(new Ema(50), _share.Id);
```

`Follow` tient l'indicateur à jour : il reçoit chaque barre de l'instrument **avant** `OnBar`. Si la stratégie voit des barres de plusieurs durées, il faut dire laquelle : `Follow(new Ema(50), _share.Id, BarPeriod.OneDay)`.

- `Value` vaut `NaN` tant que `IsReady` est faux : aucune comparaison n'est alors vraie. `Previous` est la valeur d'avant, pour détecter un croisement.
- **Split** : les prix restent bruts, mais un indicateur suivi est recalé tout seul, sans quoi un split passerait pour une chute. Un dividende en espèces ne le recale pas. Un spin-off ne peut pas l'être (le prix du titre reçu est inconnu à l'ouverture) : l'utilisateur en est averti.
- Un indicateur lit la clôture. `new Highest(20) { Input = BarInput.High }` lit autre chose : `Open`, `High`, `Low`, `Middle`, `Typical`, `Volume`.
- **Indicateur d'un indicateur** : l'alimenter à la main dans `OnBar`, `_average.Update(_rsi.Value)` ; il attend que la source soit prête. Un indicateur tenu à la main se recale avec `Rescale`.

| Indicateur | Valeur | Autres résultats |
|---|---|---|
| `Sma`, `Ema`, `Wma` | Moyenne simple, exponentielle, pondérée | |
| `Highest`, `Lowest` | Plus haut, plus bas des dernières valeurs, l'actuelle comprise | |
| `StandardDeviation` | Écart type, divisé par le nombre de valeurs | |
| `Skewness` | Asymétrie : négative quand les plus grands écarts sont sous la moyenne ; se lit plutôt sur des rendements | |
| `ZScore` | Écart à la moyenne, en écarts types | |
| `RateOfChange` | Variation en fraction (0,05 = 5 %) | |
| `BollingerBands` | Moyenne simple | `Upper`, `Lower` |
| `Macd` | Moyenne rapide moins lente | `Signal`, `Histogram` |
| `Rsi` | De 0 à 100, lissage de Wilder | |
| `Atr` | Amplitude moyenne, en prix | |
| `Adx` | Force de la tendance, de 0 à 100 | `Up` (+DI), `Down` (-DI) |
| `Stochastic` | %K, de 0 à 100 | `Signal` (%D) |
| `Vwap` | Prix moyen pondéré par les volumes | `Restart()` à l'ouverture |
| `Twap` | Prix moyen dans le temps, sans tenir compte des volumes ; un moment sans échange compte à la dernière clôture | `Restart()` à l'ouverture, sinon la nuit compte aussi |
| `OnBalanceVolume` | Volumes des hausses moins ceux des baisses | |

**Coût.** Il ne dépend pas de la longueur : une moyenne sur 200 barres coûte à peu près autant que sur 20. Une nouvelle valeur corrige des sommes au lieu de tout recalculer ; un recalcul complet, à chaque fois que toutes les valeurs ont été remplacées, efface les erreurs d'arrondi.

**Conventions.** Une moyenne exponentielle ou de Wilder part de la moyenne simple des premières valeurs. L'ATR compte la première barre, l'ADX commence à la deuxième. Un autre logiciel peut donc différer un peu sur les premières valeurs. Les tests comparent chaque indicateur à un calcul indépendant fait avec pandas.

## 6. Briques

Une stratégie courante s'écrit en assemblant des briques : hériter de `ComposedStrategy` et la décrire. Les briques envoient les ordres.

```csharp
public sealed class Trend : ComposedStrategy
{
    [Parameter(Minimum = 1)]
    public int Fast { get; init; } = 20;

    [Parameter(Minimum = 2)]
    public int Slow { get; init; } = 50;

    protected override void Compose(StrategyBuilder strategy)
        => strategy
            .BuyWhen(new CrossesAbove(new Sma(Fast), new Sma(Slow)))
            .OnlyWhen(new IsAbove(new Adx(), 25))
            .Trade(new RiskFraction(0.01))
            .StopLoss(new AtrMultiple(3))
            .TakeProfit(new RiskMultiple(2))
            .ExitWhen(new HeldFor(60));
}
```

`Compose` est appelée une fois par instrument de la session (`strategy.Instrument`). **Créer les briques et les indicateurs dedans** : ils gardent l'état d'un seul instrument. Un instrument pour lequel rien n'est demandé n'est pas négocié.

| Rôle | Méthode | S'il y en a plusieurs |
|---|---|---|
| Signal d'entrée | `BuyWhen`, `SellShortWhen` | Un seul suffit |
| Filtre des entrées | `OnlyWhen` | Tous sont nécessaires |
| Taille | `Trade` | Une seule, obligatoire |
| Sortie sur condition | `ExitWhen`, `ExitLongWhen`, `ExitShortWhen` | Une seule suffit |
| Stop fixe, stop suiveur, objectif | `StopLoss`, `TrailingStop`, `TakeProfit` | Un de chaque ; le plus proche des deux stops compte |
| Durée des barres | `OnBarsOf` | Utile si la session en a plusieurs |

| Famille | Briques |
|---|---|
| Conditions | `IsAbove`, `IsBelow`, `CrossesAbove`, `CrossesBelow`, `HeldFor` (barres en position), `OutFor` (barres depuis la dernière sortie), `AllOf`, `AnyOf`, `NoneOf`, `CustomCondition` (du code) |
| Mesures comparées | Un indicateur ou un nombre, directement ; `Measure.Of(BarInput.Close)` ; `Measure.Of(macd, m => m.Signal)` ; `Measure.Before(indicateur)`, sa valeur d'avant |
| Distances | `PriceFraction` (part du prix), `AtrMultiple` (fois l'ATR), `RiskMultiple` (fois la distance du stop à l'entrée) |
| Tailles | `FixedQuantity`, `CapitalFraction` (part du portefeuille), `RiskFraction` (part du portefeuille perdue au stop, position plafonnée à 100 % du portefeuille par défaut) |

**Ce que font les briques**

- Elles décident **à la fin de chaque barre**, une fois tous les indicateurs prêts. Entrées et sorties sur condition partent au marché.
- **Le stop et l'objectif attendent dans le marché** dès l'exécution de l'entrée, pour la quantité détenue ; quand l'un est exécuté, l'autre est annulé. En live, les deux pourraient être exécutés presque ensemble : il faudra un ordre lié (OCO) chez le courtier.
- Un signal opposé ferme la position et ouvre l'autre. Un signal dans le même sens n'ajoute rien. Deux signaux contraires à la même barre ne font rien.
- Un filtre bloque les entrées, donc aussi un retournement ; il ne bloque jamais une sortie.
- `IsAbove` reste vrai plusieurs barres : après un stop, la stratégie rentre aussitôt. Utiliser `CrossesAbove`, ou le filtre `OutFor`.
- Une cassure se compare aux barres d'avant : `new IsAbove(Measure.Of(BarInput.Close), Measure.Before(new Highest(20)))`. Sans `Before`, le plus haut comprend la barre actuelle et n'est jamais dépassé par la clôture.
- Lors d'un **split**, le stop, l'objectif et l'ordre qui attend l'ouverture sont recalés. Un spin-off ne peut pas l'être : l'utilisateur en est averti. Un dividende ne change rien.
- Le journal donne la raison de chaque entrée et de chaque sortie.

**Mélanger avec du code.** Tous les événements restent disponibles et passent **avant** les briques : préparer une valeur dans `OnBar`, puis la lire dans une `CustomCondition`. Un indicateur suivi sur un autre instrument (`Follow(new Sma(200), indice)` dans `OnStarted`) peut servir de filtre. Pour une nouvelle brique, hériter de `Condition`, `Distance`, `Size` ou `Measure`, et déclarer dans `Connect` les indicateurs dont elle dépend.

## 7. Règles

| Sujet | Règle |
|---|---|
| Horloge du système | **Interdite** : utiliser `Clock`. Contrôlée à la compilation (§8) |
| Fichiers, réseau | Permis. **L'auteur répond de la reproductibilité** : une donnée externe peut changer sans que la version de la stratégie change |
| Threads | Permis pour calculer. Les ordres ne partent que pendant un événement, sur son thread ; ailleurs, ils lèvent une erreur. Un résultat calculé à côté s'attend, ou s'utilise à un événement suivant |
| Session | Une stratégie sert une seule session ; une nouvelle est créée à chaque fois. Un champ `static` serait partagé entre les sessions : à éviter |

## 8. Compilation

Les fichiers d'une stratégie sont compilés ensemble, en mémoire, sans redémarrer Njord. Les classes abstraites servent de base aux autres ; il faut au moins une stratégie, et deux ne peuvent pas porter le même nom.

- **Langage** : C# 14, celui de .NET 10. Le code peut utiliser tout .NET et, de Njord, le domaine, les indicateurs et les stratégies ; ni les connecteurs, ni le moteur.
- **`using` implicites** : `System`, `System.Collections.Generic`, `System.IO`, `System.Linq`, `System.Net.Http`, `System.Threading`, `System.Threading.Tasks`, et tous les espaces de noms de Njord utiles à une stratégie. Les exemples de ce guide compilent tels quels, ce qu'un test vérifie.
- **Problèmes** : fichier, ligne, colonne, comme un compilateur : `Trend.cs(12,5): error CS0103: …`. Une erreur empêche d'utiliser la stratégie, un avertissement non.

| Code | Erreur trouvée par Njord |
|---|---|
| `NJ0001` | Lecture de l'horloge du système : `Now`, `UtcNow`, `Today` de `DateTime` et `DateTimeOffset`, `TimeProvider.System` |
| `NJ0002` | Classe de stratégie incorrecte : constructeur, paramètres |
| `NJ0003` | Aucune stratégie dans les fichiers |
| `NJ0004` | Deux stratégies du même nom |

- Mesurer une durée (`Stopwatch`) reste permis, par exemple pour chronométrer un calcul. Ne pas en faire dépendre une décision.
- Le contrôle de l'horloge évite une erreur ; il n'arrête pas un auteur qui voudrait le contourner. **Une stratégie n'est pas isolée** : elle a tous les droits de Njord sur la machine. Ne compiler que du code de confiance.
- Chaque stratégie est créée une fois à la compilation, pour lire ses paramètres : son constructeur s'exécute. Ouvrir fichiers et connexions dans `OnStarted`.
- **Rechargement** : une session en cours garde la version avec laquelle elle a démarré ; la suivante prend la nouvelle. La mémoire de l'ancienne est rendue quand plus rien ne l'utilise.
- Quand une stratégie échoue, l'erreur donne son fichier et sa ligne.

## 9. Bibliothèque et versions

Un dossier par stratégie, et un dossier `common` pour le code partagé :

```text
strategies/
├── common/            compilé avec chaque stratégie
│   └── ProtectedStrategy.cs
├── Crossover/         le nom de la stratégie
│   ├── Crossover.cs
│   └── data/          données de la stratégie, jamais compilées
└── Pullback/
    └── Pullback.cs
```

- **Emplacement** : `strategies/` dans le dossier de données, ou le dossier donné par `Njord:Data:StrategiesFolder`, par exemple un dépôt Git à part. Njord n'y écrit jamais.
- **Fichiers lus** : tous les `.cs`, sous-dossiers compris, et tout le contenu de `data/`, y compris celui de `common/data/`. Sont ignorés : les autres fichiers (notes, projet de l'éditeur), les dossiers `bin` et `obj`, et ceux dont le nom commence par un point.
- **Dans `common`**, ne mettre que des classes abstraites ou utilitaires : une stratégie complète apparaîtrait dans tous les dossiers.

**Version.** C'est l'empreinte (SHA-256) des fichiers de la stratégie **et** du dossier commun. Tout changement en donne une autre ; remettre les fichiers comme avant redonne l'ancienne. Modifier `common` change donc la version de toutes les stratégies, même de celles qui n'utilisent pas ce qui a changé : la règle est simple et n'oublie rien. Les fins de ligne du code ne comptent pas, pour que la version soit la même sous Windows et Linux ; dans `data/`, chaque octet compte. Un résultat sera rattaché à cette version et aux valeurs des paramètres (étape 14).

L'empreinte identifie le code, elle ne le conserve pas : garder l'historique des fichiers dans Git. La stratégie ne connaît pas encore le chemin de son dossier `data/` : sa session le lui donnera (étape 14).

**Vérifier** sans rien négocier :

```shell
Njord.Host check-strategies                # toutes
Njord.Host check-strategies Crossover      # une seule
```

```text
Crossover: correct, version 1ecddba60732
  Crossover
    fast = 20, at least 1: Bars of the fast average.
Pullback: cannot be used, version 17241924bfd4
  Pullback/Pullback.cs(29,29): error CS0115: …
```

| Code de sortie | Sens |
|---|---|
| 0 | Toutes les stratégies vérifiées sont utilisables |
| 1 | Au moins une ne l'est pas, ou un fichier est illisible |
| 2 | Nom inconnu, ou bibliothèque vide |

**Exemples** : `examples/strategies/` dans le dépôt. `Crossover` et `Breakout` assemblent des briques et partagent leur gestion du risque ; `Pullback` est écrite avec les événements. Ils montrent comment écrire une stratégie, pas comment gagner de l'argent. Pour les vérifier : `check-strategies --Njord:Data:StrategiesFolder=examples/strategies`.
