<p align="center">
  <img src="assets/logo.png" width="96" alt="Logo Pa2Click">
</p>

<h1 align="center">Pa2Click</h1>

<p align="center">Un autoclicker léger et précis pour Windows, pensé pour Roblox.</p>

---

## Fonctionnalités

- **Vitesse précise de 1 à 144 clics/s**, avec un curseur, une saisie directe et des préréglages (20, 30, 60, 100, 120, MAX = 144).
- **Un seul raccourci** : un appui lance, un nouvel appui arrête. N'importe quelle touche du clavier ou un bouton latéral de souris (Souris 4 / Souris 5). Par défaut : `F6`.
- **Bouton gauche, droit ou milieu.**
- **Maintien de touche** (onglet *Maintien*) : choisis une touche du clavier (par exemple `E`, `W` ou `Shift`) et Pa2Click la garde enfoncée comme si tu restais le doigt dessus, avec la répétition d'un vrai appui long (désactivable). Elle a son propre raccourci (`F7` par défaut). Mets le même raccourci que le clicker pour tout lancer et arrêter d'un coup.
- **Mode « Uniquement dans Roblox »** : les clics se mettent en pause dès que Roblox n'est plus la fenêtre active, pour ne jamais cliquer ailleurs par erreur.
- **Compteur de CPS en direct.**
- **Toujours au premier plan** (optionnel).
- **Thème Système / Clair / Sombre** et **couleur d'accent personnalisable** : roue de couleur, luminosité, code hexadécimal et couleurs prêtes.
- Réglages enregistrés automatiquement.

## Pourquoi 144 clics/s maximum ?

Roblox avance image par image, 60 à 240 fois par seconde selon ta « Limite de FPS ». Envoyer plus de clics que d'images ne sert à rien : les clics en trop sont fusionnés ou s'empilent dans la file d'entrée du jeu. Le jeu se met alors à laguer et les clics finissent par ne plus compter. C'est ce qui arrive à 1000 clics/s. Le maximum est fixé à 144 clics/s, soit **1 clic par image à 144 FPS**.

| Vitesse | Pour qui |
|---|---|
| **120** | Le plus fiable à 240 FPS : chaque clic dure 2 images, donc il est sûr d'être vu. |
| **144 (MAX)** | 1 clic par image, à condition que ton PC tienne au moins 144 FPS dans le jeu. |
| **60** | Si tu joues avec la limite de FPS par défaut (60). |

Pa2Click envoie chaque clic proprement : appui, court maintien, puis relâchement, à intervalle régulier. Il n'occupe quasiment pas le processeur.

**Conseil :**
- Dans les paramètres de Roblox, mets la « Limite de FPS » à 240.
- Teste ensuite 100, 120 et 144 dans un jeu de type *CPS test*, et garde la vitesse qui donne le plus de clics comptés sans lag.
- Beaucoup de jeux ont aussi un délai minimum entre deux clics côté serveur : au-delà, aller plus vite ne change rien.

## Installation

1. Télécharge `Pa2Click.exe` dans la section [Releases](../../releases).
2. Lance-le. Si Windows SmartScreen s'affiche, clique sur *Informations complémentaires* puis *Exécuter quand même* (l'exe n'est pas signé).
3. Il faut le **.NET 9 Desktop Runtime**. S'il manque, Windows propose de l'installer ; sinon, il se télécharge sur [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/9.0) (*.NET Desktop Runtime 9*, x64).

**Dans la recherche Windows :** au premier lancement, Pa2Click ajoute un raccourci dans ton menu Démarrer. Ensuite, appuie sur la touche Windows, tape `Pa2Click` et appuie sur Entrée. Range l'exe dans un dossier fixe (par exemple `Documents\Pa2Click`) : si tu le déplaces, relance-le une fois depuis son nouvel emplacement et le raccourci se met à jour tout seul.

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
| `KeyHolder.cs` | Maintien de touche : appui, répétition et relâchement via `SendInput` (scan codes) |
| `ForegroundGate.cs` | Pause quand Pa2Click ou une autre fenêtre que Roblox est au premier plan |
| `HotkeyWatcher.cs` | Raccourcis globaux (clavier et boutons latéraux de souris), partageables |
| `ThemeManager.cs` | Thème clair/sombre et couleur d'accent |
| `MainWindow.xaml(.cs)` | Interface : onglets Clicker et Réglages |
| `AppSettings.cs` | Sauvegarde des réglages |
| `Native.cs` | Appels Windows (P/Invoke) |
| `StartMenuShortcut.cs` | Raccourci dans le menu Démarrer (recherche Windows) |

## Avertissement

Utilise Pa2Click en respectant les règles de Roblox et de chaque jeu. Certains jeux interdisent les autoclickers : c'est à toi de vérifier.

## Licence

[MIT](LICENSE)
