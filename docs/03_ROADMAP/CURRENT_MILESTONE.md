# MyVidLib - État du projet

## Informations générales

- Projet : MyVidLib
- Statut : implémentation M1.3 terminée, validations techniques réussies
- Milestone actuel : M1
- Mission courante : M1.3 - Scan récursif des médias
- Dernière mission validée : M1.2 - Gestion des dossiers sources

## Missions

| Mission | Statut | comment |
|---|---|---|
| M0.1 Initialisation du dépôt | fait | https://github.com/kether59/MyVidLib |
| M0.2 Création de la solution | fait |
| M0.3 Configuration des projets | fait |
| M0.4 Première compilation | fait |
| M0.5 Mise en place des tests | fait |
| M1.1 Modèle de données | fait |
| M1.2 Gestion des dossiers sources | fait |
| M1.3 Scan récursif des médias | fait |

Les missions M1.4 à M8 restent non commencées.

## Fonctionnalités validées

- M1.2 : gestion WPF des sources, persistance SQLite et vérification de disponibilité.
- M1.3 : scan récursif manuel, suivi de progression et annulation, historique persistant, détection des changements et réconciliation prudente des absences.

## Architecture actuelle

Clean Architecture. La gestion des sources et le scan récursif sont implémentés dans Domain, Application, Infrastructure et WPF.

## Décisions techniques validées

Seules les technologies déclarées dans les documents fondateurs sont validées :
C# 14, .NET 10 LTS, WPF, MVVM, ASP.NET Core envisagé, SQLite, EF Core, FFmpeg/FFprobe, LibVLCSharp et xUnit.

Les choix du dossier Architecture sont proposés, pas validés.

## Problèmes connus

Les builds signalent des avis NU1902/NU1903 sur des dépendances NuGet préexistantes ; ils n'empêchent ni la compilation ni les tests.

## Dernière validation

- Compilation : réussie
- Tests : réussis
- Migrations EF Core : aucun changement de modèle en attente
- Démarrage WPF : fenêtre principale ouverte ; commandes de scan, d'annulation et d'historique détectées par UI Automation
- Date : 2026-12-03

## Prochaine mission

Attendre la validation explicite de M1.3 avant de commencer M1.4.

## Consignes de reprise

- Lire les documents fondateurs et les documents concernés.
- Ne pas annoncer une mission réalisée sans compilation/tests.
- Ne pas commencer M0 tant que les décisions bloquantes ne sont pas tranchées.