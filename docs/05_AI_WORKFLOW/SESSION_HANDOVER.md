# MyVidLib - Transmission de session

## État du projet

- Statut global : M1.2 implémentée, validation finale en attente
- Date : 2026-12-03

## Milestone actuel

- Identifiant : M1
- Mission en cours : M1.2 - Gestion des dossiers sources

## Dernière mission validée

- Identifiant : aucune
- Date : aucune
- Résultat : M1.2 est implémentée mais non validée

## Modifications réalisées

- Ajout de `Name` obligatoire sur `MediaRoot`.
- Ajout des cas d'utilisation Application pour ajouter, modifier, activer, désactiver, retirer, lister et vérifier les sources.
- Ajout du repository EF Core, du service de chemins Windows/UNC et de l'inscription DI.
- Ajout de la migration SQLite `20261203170812_ManageMediaRoots`.
- Modification de `MediaFile.MediaRootId` en nullable avec suppression de racine en `SET NULL`.
- Remplacement de l'écran M0 par l'interface WPF de gestion des sources.
- Ajout des tests Application et Infrastructure M1.2.

## Fichiers concernés

- `src/MyVidLib.Domain/Media/MediaRoot.cs`
- `src/MyVidLib.Domain/Media/MediaFile.cs`
- `src/MyVidLib.Application/Library/`
- `src/MyVidLib.Infrastructure/Persistence/EfMediaRootRepository.cs`
- `src/MyVidLib.Infrastructure/Scanning/MediaRootPathService.cs`
- `src/MyVidLib.Infrastructure/Persistence/Migrations/20261203170812_ManageMediaRoots.cs`
- `src/MyVidLib.Wpf/MainWindow.xaml`
- `src/MyVidLib.Wpf/ViewModels/MainViewModel.cs`
- `tests/MyVidLib.Application.Tests/MediaRootServiceTests.cs`
- `tests/MyVidLib.Infrastructure.Tests/MediaRootManagementTests.cs`

## Tests effectués

- Commandes : `dotnet build MyVidLib.sln --no-restore`, puis les trois suites de tests.
- Résultats : build réussi avec 0 erreur; Domain 1/1, Application 12/12, Infrastructure 22/22.
- Erreurs restantes : aucune erreur M1.2. Des avertissements NuGet de vulnérabilité restent ouverts sur les dépendances SQLite/Cryptography existantes.

## Problèmes connus

- Aucune implémentation M1.3 n'a été ajoutée.
- L'interface WPF n'a pas de tests automatisés dédiés dans cette mission; les tests couvrent les cas d'utilisation et l'infrastructure.
- La disponibilité UNC reste dépendante des permissions/réseau du poste Windows.

## Décisions prises

- Nom d'affichage obligatoire `MediaRoot.Name`.
- Le retrait préserve les `MediaFile`, associations, œuvres, métadonnées et historiques.
- La modification de chemin conserve `MediaRoot.Id` et ne modifie aucun `MediaFile.RelativePath`.
- L'index `AvailabilityStatus` est non unique.
- ADR concernés : aucun nouvel ADR ajouté.

## Prochaine mission

- Identifiant : M1.3
- Objectif : scanner récursif
- Prérequis : validation explicite de M1.2

## Instructions de reprise

1. Lire les documents fondateurs.
2. Lire l'état du milestone et les documents techniques concernés.
3. Vérifier l'existant dans le dépôt.
4. Continuer uniquement la mission suivante.
5. Compiler et tester avant toute déclaration de fin.