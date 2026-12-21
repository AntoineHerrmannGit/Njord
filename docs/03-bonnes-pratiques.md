# Njord — Bonnes pratiques de code

| | |
|---|---|
| **Statut** | Version 1, issue de l'atelier du 18/12/2026 |
| **Entrées** | [01-cadrage-business.md](01-cadrage-business.md), [02-architecture.md](02-architecture.md) |
| **Portée** | Tout le code de la solution : production, tests, benchmarks, scripts. S'applique aussi bien au code écrit à la main qu'au code produit par un assistant IA. |

Les règles **bloquantes** sont vérifiées automatiquement (compilateur, analyseurs, tests d'architecture, CI). Les autres relèvent de la revue de code. Une dérogation est possible si elle est justifiée dans la pull request ; si elle est durable, elle est consignée dans le journal des décisions de l'architecture.

---

## 1. Langue

| Élément | Langue |
|---|---|
| Identifiants (types, membres, variables, fichiers, projets) | **Anglais** |
| Commentaires et documentation XML | **Anglais** |
| Messages de commit, titres et descriptions de pull request | **Anglais** |
| Messages de log et d'exception | **Anglais** |
| Documents de conception (`docs/`) | Français |

Le vocabulaire de marché est celui de la profession : `Order`, `Fill`, `Bid`, `Ask`, `Spread`, `Greeks`, `PnL`.

---

## 2. Organisation du code

- **Un fichier, un type, une responsabilité.** Chaque fichier déclare un seul type (classe, interface, struct, record, enum, délégué) et porte son nom. *(bloquant : test d'architecture)*
- **Aucun type imbriqué** (*nested*) : chaque type a son propre fichier. Seule exception : une classe partielle peut s'étaler sur plusieurs fichiers nommés `Type.Partie.cs`.
- La règle vaut aussi pour les tests : doubles de test, builders, fixtures ont chacun leur fichier.
- **Espaces de noms** alignés sur l'arborescence des dossiers, déclarés au niveau du fichier (`namespace Njord.Data.Ports;`).
- **Visibilité minimale** : `internal` par défaut ; `public` uniquement pour ce que le projet expose (ports, contrats, API de stratégie).
- Classes **`sealed` par défaut** ; l'héritage est un choix explicite.
- Chaque module range ses interfaces de port dans un dossier `Ports/`.
- Code du hot path rangé dans un dossier `HotPath/` du projet concerné.

### 2.1 Régions business

Pour qu'un humain comprenne une classe en la parcourant, ses membres sont regroupés dans des **régions nommées selon l'intention métier**, et non selon leur nature technique.

```csharp
public sealed class PreTradeRiskEngine
{
    #region Construction and limits
    // fields, constructor, limit configuration
    #endregion

    #region Order validation
    // Validate(), checks on size, notional, price collars
    #endregion

    #region Position tracking
    // ApplyFill(), current exposure per instrument
    #endregion

    #region Kill switch
    // Engage(), Release(), IsEngaged
    #endregion
}
```

- Le **nom d'une région décrit une capacité métier**, en anglais : `Order validation`, `Position tracking`, `Gap detection`, `Walk-forward split`.
- **Interdit** : les régions techniques (`Fields`, `Properties`, `Constructors`, `Private methods`, `Interface implementation`), qui n'apprennent rien au lecteur.
- Une région regroupe **tout** ce qui sert la même capacité : champs, propriétés, méthodes publiques et leurs méthodes privées d'aide. Les champs et le constructeur partagés par toute la classe vont dans une première région `Construction`, ou `Construction and <état principal>`.
- Les régions **ne s'imbriquent pas**.
- Les **petits types** n'en ont pas : records, structs, enums, interfaces de port et classes de moins d'une centaine de lignes ou avec une seule capacité.
- Une classe qui accumule trop de régions signale une **responsabilité trop large** : on la découpe plutôt que d'ajouter une région. Repère : au-delà de 5 régions, la découpe se discute en revue.
- Les tests suivent la même logique : dans un fichier de tests business, une région par scénario ou groupe de scénarios (`Rejection on max position`, `Acceptance within limits`).

---

## 3. Style et nommage

Conventions **Microsoft**, fixées dans `.editorconfig` et appliquées par `dotnet format`. *(bloquant : `dotnet format --verify-no-changes` en CI)*

| Élément | Convention | Exemple |
|---|---|---|
| Types, méthodes, propriétés, événements, constantes | PascalCase | `OrderBook`, `ComputePnl()`, `MaxPosition` |
| Interfaces | `I` + PascalCase | `IMarketDataStore` |
| Paramètres, variables locales | camelCase | `orderId`, `fillPrice` |
| Champs privés | `_camelCase` | `_clock`, `_positions` |
| Méthodes asynchrones | suffixe `Async` | `LoadSeriesAsync()` |
| Paramètres génériques | `T` + PascalCase | `TEvent` |

Autres règles :

- `var` quand le type est évident à la lecture de la ligne ; type explicite sinon.
- Accolades toujours, même pour une instruction unique.
- Une instruction par ligne ; lignes de 140 caractères au plus.
- **Expression body à la ligne** : dans un membre à corps d'expression (méthode, propriété, accesseur, constructeur, opérateur, fonction locale), le `=>` commence toujours une nouvelle ligne indentée, jamais sur la ligne de la déclaration. La signature se lit seule, la logique en dessous. Les lambdas et les branches d'expressions *switch* ne sont pas concernées. *(bloquant : test d'architecture)*

```csharp
// Oui
public Timestamp Now
    => new(_nowNanoseconds);

// Non
public Timestamp Now => new(_nowNanoseconds);
```
- Expressions *switch* et *pattern matching* plutôt que des chaînes de `if`/`else if`.
- **Lisibilité humaine d'abord.** Le code doit se lire sans effort par un humain : entre deux écritures équivalentes, choisir la plus explicite, même si elle est plus longue. Pas de syntaxe astucieuse quand une forme simple dit la même chose (motifs imbriqués, `{ }` pour « non nul », opérateurs enchaînés) ; un motif compliqué se remplace par une conversion explicite (`??`, variable intermédiaire nommée). Le hot path ne fait pas exception : un gain de performance qui coûte en lisibilité doit être mesuré par un benchmark et commenté.
```csharp
// Oui
FutureTerms future => future.Underlying ?? InstrumentId.None,

// Non
FutureTerms { Underlying: { } underlying } => underlying,
```
- Pas de nombres magiques : constantes nommées ou paramètres de configuration.

---

## 4. Compilateur et analyse statique

Configuration commune dans `Directory.Build.props`, à la racine. *(bloquant)*

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
</Project>
```

- Analyseurs **intégrés au SDK .NET uniquement**, sans analyseur tiers.
- **Nullable activé** partout : `!` (null-forgiving) interdit sauf justification en commentaire.
- La sévérité des règles se règle dans `.editorconfig`, jamais par des `#pragma warning disable` dispersés. Une suppression locale exceptionnelle porte une justification (`[SuppressMessage(..., Justification = "...")]`).

---

## 5. Conception

### 5.1 Interfaces et injection

- **Interfaces aux frontières** : ports entre modules, accès aux I/O (disque, réseau, bus), horloge, systèmes externes, points d'extension (plugins, modèles).
- Une interface est aussi justifiée quand il faut **substituer une dépendance dans un test** (comportement non déterministe, coûteux ou externe).
- Pas d'interface « par principe » pour une classe interne à implémentation unique, testable telle quelle.
- **Injection par constructeur uniquement**, des services eux-mêmes, par leur interface quand ils en ont une. Pas de *service locator* : aucun code ne reçoit `IServiceProvider`, ne résout un service ni n'en crée par le conteneur, hors des classes de composition. Pas d'état statique mutable, pas de singleton maison.
- **Chaque projet enregistre ses services** dans une classe d'extension `<Projet>ServiceCollectionExtensions`, qui lit aussi sa propre section de configuration (`AddMarketDataHistory(section)`). Le host se contente de les appeler dans sa classe `*Composition`. Un plugin s'enregistre par son `IPluginRegistration`. Ces classes sont les seules à toucher au conteneur.
- **Plusieurs services d'un même port** ne s'injectent jamais en `IEnumerable<T>` : ils implémentent `IKeyedService<TKey>`, et le consommateur reçoit une `IServiceFactory<TKey, TService>` qui donne le service d'une clé (`AddKeyedServiceFactory`).
- **Un constructeur ne fait rien d'autre qu'assigner et valider** : ni disque, ni réseau, ni thread. Sinon le conteneur ne peut pas construire le graphe sans effet de bord.
- **Le conteneur est validé à sa construction** (`ValidateOnBuild`, `ValidateScopes`), dans tous les environnements, et un test construit tout le graphe de chaque host.
- **Composition plutôt qu'héritage.**
- Seul le composition root de chaque host connaît les implémentations concrètes (voir architecture §6.3).

### 5.2 Immutabilité

- **Immuable par défaut** : `record` pour les objets valeur, `readonly record struct` pour les petites valeurs et les événements, propriétés `init`.
- Les collections exposées sont en lecture seule (`IReadOnlyList<T>`, `IReadOnlyDictionary<TKey, TValue>`, `FrozenDictionary` pour les tables figées).
- La mutabilité est **confinée et explicite** : état interne d'un service, slots pré-alloués du hot path, builders.
- Les règles de représentation des prix, quantités et horodatages sont celles de l'architecture : virgule fixe sur `long` (`ADR-009`), `Timestamp` en nanosecondes UTC, horloge injectée, **jamais `DateTime.Now`** dans le code métier (`ADR-010`). *(bloquant : test d'architecture)*

### 5.3 Repères de taille et de complexité

Repères **indicatifs**, non bloquants. Un dépassement se justifie en revue.

| Repère | Seuil |
|---|---|
| Longueur d'une méthode | < 30 lignes |
| Longueur d'une classe | < 300 lignes |
| Paramètres d'une méthode | ≤ 4 (au-delà : objet d'options ou record) |
| Imbrication | < 3 niveaux |

Préférer les **clauses de garde** (sortie anticipée) aux `if` imbriqués.

---

## 6. Gestion des erreurs

| Situation | Mécanisme |
|---|---|
| Bug, violation de contrat (argument invalide, état impossible) | **Exception** (`ArgumentException`, `InvalidOperationException`…), via les helpers `ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException.ThrowIfNegative`… |
| Échec attendu du métier (ordre rejeté, donnée absente, compilation échouée, limite de risque atteinte) | **Type résultat explicite** retourné par la méthode |
| Hot path | **Aucune exception en fonctionnement normal** : codes de résultat dans les structs d'événement |

Règles :

- Jamais de `catch` vide ; jamais de `catch (Exception)` hors des frontières (boucle d'un service, handler du bus, exécution d'une stratégie), où l'exception est journalisée puis traitée selon la politique du composant.
- Ne pas utiliser d'exception pour piloter un flux normal.
- Les types résultat sont des `readonly record struct` propres à chaque cas (`OrderValidationResult`, `CompilationResult`), qui décrivent la raison de l'échec. Pas de bibliothèque `Result<T>` générique externe.

---

## 7. Asynchrone et concurrence

| Contexte | Règle |
|---|---|
| **Hot path** | **Aucun `async`**, aucune tâche, aucun verrou : threads dédiés et anneaux (architecture §4). |
| **I/O** (ingestion, disque, bus, connecteurs) et **interface** | `async`/`await` de bout en bout. |
| **Calcul pur** (pricing, indicateurs, optimisation) | Parallélisme par threads (`Parallel.For`, partitionnement), sans `async`. |

Règles :

- **`CancellationToken` propagé** sur toute opération longue ou d'I/O ; c'est le dernier paramètre.
- **Jamais de `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`.** *(bloquant : analyseur)*
- Pas d'`async void`, sauf gestionnaires d'événements de l'UI.
- `ConfigureAwait(false)` dans les bibliothèques hors UI.
- **Éviter les états et ressources partagés** : préférer des données immuables, des messages ou un propriétaire unique par état. Si un partage est inévitable, le verrou est explicite, minimal et documenté.

---

## 8. Performance

- Les règles du hot path de l'architecture (§4.2) sont impératives : zéro allocation en régime établi, structs pré-allouées, pas de LINQ, de closure, d'`async`, de chaîne formatée ni d'I/O synchrone.
- Hors hot path, on écrit d'abord un code clair. On optimise **sur mesure** (BenchmarkDotNet, profileur), jamais sur intuition.
- Sur les chemins fréquents (ingestion, agrégation, rejeu) : `Span<T>`, `ArrayPool<T>`, `stackalloc` raisonné, pas d'allocation par élément.
- Toute optimisation non évidente est commentée (le *pourquoi*) et couverte par un benchmark.

---

## 9. Journalisation

- **Logs structurés** : gabarits avec paramètres nommés, jamais d'interpolation de chaîne dans le message.
- **`LoggerMessage` obligatoire** dans les services et chemins fréquents (ingestion, moteur, bus, workers), regroupé par composant dans une classe `<Composant>Log` avec des `EventId` stables.
- `ILogger` en direct toléré pour les logs rares (démarrage, configuration, interface).
- **Hot path** : aucun appel à `ILogger` ; des événements de log sont écrits dans l'anneau et mis en forme par un consommateur dédié.
- **Jamais de secret** (clé d'API, identifiant de broker) ni de donnée personnelle dans les logs.

| Niveau | Usage |
|---|---|
| `Critical` | Arrêt d'un composant, intégrité menacée (journal d'événements, état des ordres) |
| `Error` | Échec qui demande une action |
| `Warning` | Fonctionnement dégradé, récupéré automatiquement |
| `Information` | Cycle de vie : démarrage, connexion, lancement d'un run, déploiement d'une stratégie |
| `Debug` / `Trace` | Diagnostic, désactivé par défaut |

---

## 10. Documentation du code

- **Commentaires XML obligatoires** sur tout type et membre `public` : ports, contrats, API de stratégie, points d'extension. *(bloquant : CS1591 en erreur dans les projets de production)*
- Dans le code, un commentaire explique le **pourquoi** (contrainte, choix, piège), jamais le *quoi*.
- Pas de code commenté laissé dans le dépôt.
- Les décisions structurantes vont dans le journal des décisions de l'architecture (ADR), pas dans des commentaires.
- `TODO` interdit sans référence à une tâche ou une exigence (`// TODO(DATA-12): ...`).

---

## 11. Tests

### 11.1 Deux familles, toutes deux obligatoires

| Famille | Objet | Portée | Projet |
|---|---|---|---|
| **Tests techniques** | La technique pure : un algorithme, une structure de données, un adaptateur, un sérialiseur | Unitaire : une classe ou un petit groupe | `tests/Njord.<Projet>.Tests` |
| **Tests business** | Une fonctionnalité de bout en bout : un résultat cohérent produit par plusieurs méthodes, classes ou services | Transverse : modules réellement assemblés | `tests/Njord.Business.Tests`, un dossier par fonctionnalité |

- Les deux familles sont **nécessaires** pour qu'une fonctionnalité soit terminée ; **l'ordre d'écriture est libre**.
- Un **bug corrigé** laisse toujours un test qui le reproduit.
- Le pricing est validé contre des valeurs de référence figées (QuantLib, formules fermées, littérature) (`PRC-06`).

### 11.2 Écriture

- Framework : **xUnit**.
- Nom de test : phrase qui décrit le comportement, en anglais, mots séparés par `_` : `Order_exceeding_max_position_is_rejected`.
- Structure **Given / When / Then**, marquée par des commentaires dans le corps du test.
- Données de test construites par des **builders** (`OrderBuilder`, `InstrumentBuilder`), chacun dans son fichier.
- Tests business : **vrais modules assemblés** ; seuls l'horloge, le disque et l'extérieur (vendors, brokers) sont simulés.

```csharp
[Fact]
public void Order_exceeding_max_position_is_rejected()
{
    // Given
    var risk = new RiskEngineBuilder().WithMaxPosition(instrument, 1_000).Build();
    var order = new OrderBuilder().Buy(instrument, quantity: 1_001).Build();

    // When
    var result = risk.Validate(order);

    // Then
    Assert.False(result.IsAccepted);
    Assert.Equal(RejectionReason.MaxPositionExceeded, result.Reason);
}
```

### 11.3 Qualités exigées

- **Déterministes** : horloge simulée, graines aléatoires fixées, aucune dépendance au réseau ni à l'ordre d'exécution.
- **Indépendants** : chaque test prépare son propre contexte.
- **Rapides** : les tests techniques s'exécutent en millisecondes ; les tests lents sont marqués et regroupés.
- Les doubles de test (*fakes*, *stubs*) sont écrits à la main, chacun dans son fichier. Pas de bibliothèque de mock.

---

## 12. Dépendances et packages

- **Central Package Management** : toutes les versions sont déclarées une seule fois dans `Directory.Packages.props`. *(bloquant)*
- Versions épinglées, fichier de verrouillage (`packages.lock.json`) versionné, restauration en mode verrouillé en CI.
- Toute nouvelle dépendance doit d'abord figurer dans la liste des dépendances autorisées (architecture §14), avec sa justification.
- Mises à jour volontaires et groupées, jamais au fil de l'eau.

---

## 13. Git et pull requests

- **Trunk-based** : `main` est toujours vert et livrable.
- Une **branche courte par tâche** : `feature/<sujet>`, `fix/<sujet>`, `refactor/<sujet>`, `docs/<sujet>`. Elle vit quelques jours au plus.
- Intégration uniquement par **pull request**, après CI verte et revue.
- **Merge bloqué tant que la CI n'est pas verte** : la branche `main` est protégée sur GitHub. Le check obligatoire `CI passed` n'est vert que si le build, tous les tests et la vérification du formatage réussissent sous Windows et sous Linux. Pas de push direct sur `main`. *(bloquant : protection de branche GitHub)*
- **Branche supprimée au merge** : GitHub supprime automatiquement la branche distante d'une pull request mergée. En local, `fetch.prune` retire les références distantes disparues, et la branche locale est supprimée après le merge (`git switch main`, `git pull`, `git branch -d <branche>`).
- Messages au format **Conventional Commits**, en anglais : `feat(data): add gap detection to quality check`, `fix(risk): reject orders above max notional`.
- Une pull request = une intention ; elle référence l'exigence ou l'ADR concerné.

---

## 14. Contrôles automatisés

| Contrôle | Contenu | Quand |
|---|---|---|
| **CI Windows + Linux** | Build, tests techniques et business, `dotnet format --verify-no-changes` | Chaque pull request et chaque commit sur `main` |
| **Tests d'architecture** | Règles de couches (métier ↛ technique, présentation, hosts), un type par fichier, aucun type imbriqué, pas de `DateTime.Now` dans le métier, pas de service locator, régions business, pas d'attente bloquante, expression body à la ligne | Avec les tests, en CI |
| **Benchmarks de non-régression** | Latence et allocations des étapes du hot path comparées à une référence ; échec en cas de régression | En CI sur les projets du hot path |
| **Revue de code** | Checklist du §16 | Chaque pull request |

---

## 15. Développement assisté par IA

- Le fichier **`CLAUDE.md`** à la racine résume ces règles et renvoie vers `docs/`. Il est tenu à jour quand une règle change.
- **Tests avant fusion** : l'assistant fait passer localement build, tests et formatage avant de proposer une pull request.
- **Relecture humaine** obligatoire de tout code généré avant fusion, avec une attention particulière au hot path, au pricing, au risque et à l'exécution des ordres.
- Le code généré suit exactement les mêmes règles que le code écrit à la main.

---

## 16. Checklist de revue

- [ ] La PR a une seule intention et référence une exigence ou un ADR.
- [ ] Les règles de couches sont respectées ; aucune nouvelle dépendance non autorisée.
- [ ] Un type par fichier, aucun type imbriqué, visibilité minimale, `sealed` par défaut.
- [ ] Le code se lit sans effort ; aucune écriture astucieuse là où une forme explicite suffit.
- [ ] Membres regroupés en régions business (aucune région technique), si la taille du type le justifie.
- [ ] Les erreurs suivent le §6 (exception pour un bug, résultat pour un échec attendu).
- [ ] Pas d'`async` sur le hot path ; `CancellationToken` propagé ailleurs ; aucun appel bloquant.
- [ ] Aucun état partagé non justifié.
- [ ] Prix en virgule fixe, temps via l'horloge injectée.
- [ ] Tests techniques **et** business présents, déterministes.
- [ ] API publique documentée ; commentaires expliquant le pourquoi.
- [ ] Logs structurés, sans secret ; `LoggerMessage` sur les chemins fréquents.
- [ ] Hot path : benchmark à jour, aucune allocation introduite.
- [ ] Code généré par IA relu ligne à ligne sur les zones sensibles.

---

## 17. Journal des décisions

| Date | Décision |
|---|---|
| 18/12/2026 | Code, commentaires, commits et logs en anglais ; documents de conception en français. |
| 18/12/2026 | Compilation stricte : nullable, warnings as errors, analyseurs du SDK uniquement. |
| 18/12/2026 | Erreurs : exceptions pour les bugs, types résultat pour les échecs attendus, aucune exception sur le hot path. |
| 18/12/2026 | Immuable par défaut ; classes `sealed` par défaut. |
| 18/12/2026 | Tests techniques et tests business, tous deux obligatoires, ordre d'écriture libre ; tests business en Given / When / Then. |
| 18/12/2026 | Pas d'`async` sur le hot path ; `async` pour les I/O et l'UI ; threads pour le calcul pur ; pas de blocage sur une tâche ; états partagés évités. |
| 18/12/2026 | API publique documentée en XML ; commentaires sur le pourquoi. |
| 18/12/2026 | Conventions de nommage Microsoft, appliquées par `.editorconfig` et `dotnet format`. |
| 18/12/2026 | Repères de taille et de complexité indicatifs. |
| 18/12/2026 | Logs structurés ; `LoggerMessage` sur les chemins fréquents, `ILogger` direct toléré ailleurs. |
| 18/12/2026 | Trunk-based, branches courtes, pull requests, Conventional Commits. |
| 18/12/2026 | CI Windows + Linux, tests d'architecture, benchmarks de non-régression, revue de code. |
| 18/12/2026 | Interfaces aux frontières et pour la substitution en test ; injection par constructeur ; pas de service locator ; aucun type imbriqué. |
| 21/12/2026 | Composition par projet : une classe d'extension par projet, qui lit sa section de configuration ; factory par clé à la place des listes de services ; plugins enregistrés par leur `IPluginRegistration` ; `IServiceProvider` réservé aux classes de composition ; conteneur validé au démarrage (architecture `ADR-023`). |
| 18/12/2026 | Central Package Management, versions épinglées. |
| 18/12/2026 | `CLAUDE.md` du projet ; tests locaux avant PR ; relecture humaine du code généré. |
| 18/12/2026 | Régions business pour la lisibilité : membres regroupés par capacité métier, régions techniques interdites, pas d'imbrication, pas de régions dans les petits types. |
| 19/12/2026 | Expression body : le `=>` d'un membre commence toujours une nouvelle ligne indentée ; lambdas et expressions *switch* exclues. |
| 19/12/2026 | Merge d'une pull request dans `main` bloqué tant que le check `CI passed` (build, tests, format sur Windows et Linux) n'est pas vert ; branche `main` protégée. |
| 19/12/2026 | Branche d'une pull request supprimée au merge, sur GitHub (automatique) et en local. |
| 19/12/2026 | Lisibilité humaine d'abord : l'écriture la plus explicite l'emporte ; une optimisation qui nuit à la lisibilité doit être mesurée et commentée. |
