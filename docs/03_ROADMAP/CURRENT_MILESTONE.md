# MyVidLib - État du projet

## Informations générales

- Projet : MyVidLib
- Statut : implémentation M1.2 terminée, validation finale en attente
- Milestone actuel : M1
- Mission courante : M1.2 - Gestion des dossiers sources
- Dernière mission validée : aucune

## Missions

| Mission | Statut | comment |
|---|---|---|
| M0.1 Initialisation du dépôt | fait | https://github.com/kether59/MyVidLib |
| M0.2 Création de la solution | fait |
| M0.3 Configuration des projets | fait |
| M0.4 Première compilation | fait |
| M0.5 Mise en place des tests | fait |
| M1.1 Modèle de données | fait |
| M1.2 Gestion des dossiers sources | Implémentée, validation en attente |

Les missions M1.3 à M8 restent non commencées.

## Fonctionnalités validées

Aucune.

## Architecture actuelle

Clean Architecture initialisée. La gestion des dossiers sources est implémentée dans Domain, Application, Infrastructure et WPF.

## Décisions techniques validées

Seules les technologies déclarées dans les documents fondateurs sont validées :
C# 14, .NET 10 LTS, WPF, MVVM, ASP.NET Core envisagé, SQLite, EF Core, FFmpeg/FFprobe, LibVLCSharp et xUnit.

Les choix du dossier Architecture sont proposés, pas validés.

## Problèmes connus

Aucune implémentation existante ne permet encore de confirmer les décisions proposées.

## Dernière validation

- Compilation : réussie
- Tests ciblés M1.2 : réussis
- Date : 2026-12-03

## Prochaine mission

Attendre la validation explicite de M1.2 avant de commencer M1.3.

## Consignes de reprise

- Lire les documents fondateurs et les documents concernés.
- Ne pas annoncer une mission réalisée sans compilation/tests.
- Ne pas commencer M0 tant que les décisions bloquantes ne sont pas tranchées.