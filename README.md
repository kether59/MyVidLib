# MyVidLib

**My Video Library** — Gestionnaire personnel de bibliothèque multimédia pour Windows.

MyVidLib centralise et organise une bibliothèque personnelle de films, séries et animés stockés sur différents supports locaux ou réseau, **sans jamais déplacer, renommer ou supprimer automatiquement** les fichiers originaux.

## État du projet

| Jalon | Description | Statut |
|-------|-------------|--------|
| M0 | Initialisation technique | Terminé |
| M1.1 | Modèle de données | Terminé |
| M1.2 | Gestion des dossiers sources | Terminé |
| M1.3 | Scan récursif des médias | Terminé |
| M1.4 | Identification locale et revue des propositions | En attente de validation du propriétaire |
| **M1.5** | Analyse technique des médias | Implémentation en revue; distribution FFprobe et validations de bout en bout en attente |
| M1.6–M8 | Fonctionnalités métier suivantes | Non commencées |

Le jalon courant est **M1.5**. MyVidLib gère les sources locales, scanne les médias, propose une identification à valider explicitement et implémente l’analyse technique des médias. M1.4 reste en attente de validation du propriétaire; M1.5 ne doit pas être considéré comme validé avant la revue et la levée de ses prérequis de distribution.

L’analyse FFprobe est implémentée avec persistance transactionnelle, annulation et concurrence bornée. Aucun binaire FFprobe n’est actuellement intégré : aucune distribution précise n’a été sélectionnée et vérifiée juridiquement. Les analyses réelles MP4/MKV ne sont donc pas encore validées.

## Prérequis

- Windows 10 ou Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (LTS)
- Visual Studio Code (recommandé) ou Visual Studio 2022/2026
- Git

> L’application WPF nécessite Windows. Les projets et suites de tests non-WPF peuvent être compilés et exécutés sous Linux.

## Architecture

```text
MyVidLib/
├── MyVidLib.sln
├── Directory.Build.props          # Propriétés communes (NRT, ImplicitUsings, C# 14)
├── Directory.Packages.props       # Versions NuGet centralisées
├── src/
│   ├── MyVidLib.Domain/           # Entités et règles métier
│   ├── MyVidLib.Application/      # Cas d’utilisation, DTO et interfaces
│   ├── MyVidLib.Infrastructure/   # EF Core/SQLite, fichiers et FFprobe
│   └── MyVidLib.Wpf/              # Présentation WPF et composition root
└── tests/
    ├── MyVidLib.Domain.Tests/
    ├── MyVidLib.Application.Tests/
    └── MyVidLib.Infrastructure.Tests/
```

### Règles de dépendance

- **Domain** → aucune dépendance projet
- **Application** → Domain
- **Infrastructure** → Application, Domain
- **Wpf** → Application, Infrastructure (composition root uniquement)
- Les ViewModels n’accèdent jamais directement à EF Core, SQLite ou au système de fichiers.

## Installation de l’environnement

```bash
# Cloner le dépôt
git clone <url-du-dépôt> MyVidLib
cd MyVidLib

# Restaurer les packages
dotnet restore
```

## Compilation

```bash
dotnet build
```

Configuration Debug par défaut. Pour Release :

```bash
dotnet build -c Release
```

## Exécution des tests

```bash
dotnet test
```

Ou par projet :

```bash
dotnet test tests/MyVidLib.Domain.Tests
dotnet test tests/MyVidLib.Application.Tests
dotnet test tests/MyVidLib.Infrastructure.Tests
```

## Lancement de l’application

Sous **Windows** uniquement :

```bash
dotnet run --project src/MyVidLib.Wpf
```

Ou ouvrir `MyVidLib.sln` dans Visual Studio / VS Code et lancer le projet `MyVidLib.Wpf`.

Au démarrage, l’application :

1. Configure Serilog (console + fichiers journaliers dans `%LOCALAPPDATA%\MyVidLib\Logs`)
2. Démarre le Host .NET avec injection de dépendances
3. Applique les migrations EF Core à `%LOCALAPPDATA%\MyVidLib\myvidlib.db` et récupère les tentatives d’analyse interrompues
4. Affiche la fenêtre principale

> Le démarrage applique automatiquement les migrations à la base locale. Sauvegardez cette base avant toute mise à jour de l’application.

## Capacités actuelles

- Gestion des dossiers sources et de leur disponibilité.
- Mode de comparaison sensible ou insensible à la casse, choisi manuellement pour chaque source.
- Scan récursif manuel avec progression, annulation et historique.
- Propositions d’identification locale soumises à une résolution explicite.
- Analyse technique FFprobe : conteneur, durée, flux vidéo/audio/sous-titres, dispositions et métadonnées HDR disponibles.
- Réanalyse contrôlée, conservation du dernier résultat réussi en cas d’échec et affichage des pistes dans une fenêtre dédiée.

L’analyse technique nécessite un exécutable FFprobe. Son chemin peut être configuré et testé depuis la fenêtre Technical Media Analysis; ce réglage est enregistré dans `%LOCALAPPDATA%\MyVidLib\ffprobe-path.txt`. La résolution privilégie ce chemin, puis une éventuelle distribution intégrée, puis `MYVIDLIB_FFPROBE_PATH` en développement/test uniquement. Aucun binaire n’est téléchargé ou intégré par l’application, et la configuration seule ne lance aucune analyse.

## Dépendances principales

| Package | Usage |
|---------|--------|
| CommunityToolkit.Mvvm | MVVM et commandes |
| Microsoft.Extensions.Hosting / DependencyInjection | Hébergement et composition des services |
| Entity Framework Core + SQLite | Persistance locale et migrations |
| Serilog + Sinks (Console, File) | Journalisation structurée |
| xUnit + Microsoft.NET.Test.Sdk | Tests unitaires et d’intégration SQLite |

## Documents de référence

Les documents fondateurs se trouvent dans le dossier parent / documentation du projet :

- `DATA_MODEL.md` (V2.3.1) — modèle de données conceptuel validé
- `CODING_CONVENTIONS.md` — conventions de code
- `SOFTWARE_ARCHITECTURE.md` — architecture logicielle
- `TECHNICAL_STACK.md` — pile technique
- `PROJECT_VISION.md` — vision produit

Le modèle de données est **validé** : il ne doit pas être modifié ni traduit en code EF Core sans autorisation explicite.

## Prochaines étapes

Terminer la revue de M1.5, valider M1.4 avec le propriétaire et choisir/auditer une distribution FFprobe avant tout empaquetage. Les analyses réelles MP4/MKV et le lancement runtime WPF restent à vérifier.

---

*MyVidLib — M1.5 Technical Media Analysis (under review)*
