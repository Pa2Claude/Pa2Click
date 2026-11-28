<p align="center">
  <img src="assets/logo.png" width="96" alt="Logo Pa2Click">
</p>

<h1 align="center">Pa2Click</h1>

<p align="center">Un autoclicker léger et précis pour Windows, pensé pour Roblox.</p>

---

## Fonctionnalités

- **Vitesse précise de 1 à 100 clics/s**, avec un curseur, une saisie directe et des préréglages (10, 20, 30, 50, 75, MAX).
- **Un seul raccourci** : un appui lance, un nouvel appui arrête. N'importe quelle touche du clavier ou un bouton latéral de souris (Souris 4 / Souris 5). Par défaut : `F6`.
- **Bouton gauche, droit ou milieu.**
- **Mode « Uniquement dans Roblox »** : les clics se mettent en pause dès que Roblox n'est plus la fenêtre active, pour ne jamais cliquer ailleurs par erreur.
- **Compteur de CPS en direct.**
- **Toujours au premier plan** (optionnel).
- **Thème Système / Clair / Sombre** et **couleur d'accent personnalisable** : roue de couleur, luminosité, code hexadécimal et couleurs prêtes.
- Réglages enregistrés automatiquement.

## Pourquoi 100 clics/s maximum ?

Roblox lit la souris une fois par image (60 à 240 fois par seconde selon ta limite de FPS). Au-delà d'environ 100 clics/s, les clics en trop s'empilent dans la file d'entrée du jeu : Roblox se met à laguer et les clics finissent par ne plus être pris en compte.

Pa2Click envoie donc chaque clic proprement : appui, court maintien, puis relâchement, à intervalle régulier. Il n'occupe quasiment pas le processeur.

**Conseil :** dans les paramètres de Roblox, monte la « Limite de FPS » à 240 pour que le plus de clics possible soient comptés. Si un jeu précis lag encore, baisse la vitesse à 50–75.

## Installation

1. Télécharge `Pa2Click.exe` dans la section [Releases](../../releases).
2. Lance-le. Si Windows SmartScreen s'affiche, clique sur *Informations complémentaires* puis *Exécuter quand même* (l'exe n'est pas signé).
3. Il faut le **.NET 9 Desktop Runtime**. S'il manque, Windows propose de l'installer ; sinon, il se télécharge sur [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/9.0) (*.NET Desktop Runtime 9*, x64).

## Utilisation

1. Choisis ta vitesse et ton bouton.
2. Va dans Roblox et appuie sur ton raccourci (`F6` par défaut) pour lancer.
3. Appuie de nouveau pour arrêter.

Le clic se fait à la position actuelle du curseur. Les réglages sont stockés dans `%AppData%\Pa2Click\settings.json`.

## Compiler depuis les sources

Il faut le [SDK .NET 9](https://dotnet.microsoft.com/download/dotnet/9.0).

```powershell
dotnet publish Pa2Click.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

L'exécutable est créé dans `dist\Pa2Click.exe`.

## Structure

| Fichier | Rôle |
|---|---|
| `ClickEngine.cs` | Moteur de clic : thread dédié, minuterie haute précision, envoi via `SendInput`, détection de Roblox au premier plan |
| `HotkeyWatcher.cs` | Raccourci global (clavier et boutons latéraux de souris) |
| `ThemeManager.cs` | Thème clair/sombre et couleur d'accent |
| `MainWindow.xaml(.cs)` | Interface : onglets Clicker et Réglages |
| `AppSettings.cs` | Sauvegarde des réglages |
| `Native.cs` | Appels Windows (P/Invoke) |

## Avertissement

Utilise Pa2Click en respectant les règles de Roblox et de chaque jeu. Certains jeux interdisent les autoclickers : c'est à toi de vérifier.

## Licence

[MIT](LICENSE)
