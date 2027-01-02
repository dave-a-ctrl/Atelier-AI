# Atelier AI

> **In short (English).** Atelier AI is a Windows 11 desktop app that hosts Claude Code and Codex CLI side by side. Each project keeps a short memory, so a new conversation, with either client, starts without retyping the context. It also shows renders, pending decisions and GPU use, which helps with 3D work. The interface is in French. Created by [Valentin Gaulin](https://github.com/dave-a-ctrl). MIT license.

Un projet de [**Valentin Gaulin**](https://github.com/dave-a-ctrl), Technical Artist.

Un espace de travail Windows 11 x64 pour passer de **Claude Code** à **Codex CLI** sans ressaisir le contexte du projet. Interface en français, terminaux intégrés, une mémoire courte par projet et des outils adaptés à la 3D.

[**Télécharger la version Windows**](https://github.com/dave-a-ctrl/Atelier-AI/releases/latest) · [Guide détaillé](docs/guide.md) · [Historique des versions](CHANGELOG.md) · [Signaler un problème](https://github.com/dave-a-ctrl/Atelier-AI/issues)

![Vue d’ensemble d’Atelier AI : une carte par conversation, avec la demande, la réponse et les derniers rendus, et à droite ce qui attend l’utilisateur](docs/captures/vue-d-ensemble.png)

*Les projets visibles sur les captures sont inventés.*

## À quoi ça sert

Quand plusieurs projets avancent en même temps avec des assistants en ligne de commande, il faut sans cesse réexpliquer le contexte, retrouver quelle conversation attend une réponse et où sont les dernières images. Atelier AI réunit ces conversations dans une fenêtre et garde, pour chaque projet, une fiche issue des rapports que les assistants écrivent en fin de session. Les clients restent ceux d’origine : Atelier AI les lance, il ne les remplace pas.

## Fonctions principales

### Reprendre sans tout réexpliquer

- **Reprise courte** : une nouvelle conversation démarre avec une fiche de 3 200 caractères au plus (objectifs, état, prochaine étape), avec Claude Code ou Codex.
- **Fin de session** : l’assistant écrit un rapport Markdown, et Atelier AI met la fiche à jour sans appel supplémentaire au modèle.
- **Sessions qui continuent** : la fenêtre peut être fermée pendant que les clients travaillent. Les onglets reviennent à la réouverture.

![Une session : le terminal du client, les projets et leur état à gauche, les pages du projet en haut](docs/captures/session.png)

### Commenter et comparer des rendus

- **Notes sur une image** : entourer une zone, tracer une flèche ou dessiner, puis écrire ou dicter une note. La copie annotée et le texte des notes sont placés dans la conversation, sans être envoyés.
- **Variantes** : zoom, comparaison de deux versions avec un curseur, dossiers de livraison datés en premier.

![Notes sur un rendu : deux zones entourées et une flèche, chacune avec sa note numérotée](docs/captures/annoter-un-rendu.png)

### Décider au même endroit

- **Décisions** : les validations demandées par les clients et les rendus soumis à un avis, tous projets confondus.
- **Retour arrière** : chaque tâche liste les fichiers créés, modifiés ou supprimés, et peut être annulée.

![Comparaison avant et après d’un rendu, avec un curseur entre les deux images](docs/captures/decisions-avant-apres.png)

### Faire travailler les projets ensemble

- **Mémoire partagée** : recherche dans les rapports de tous les projets, et réglages retenus par l’utilisateur, avec des exceptions par projet.
- **Échanges** : un projet pose une question à un autre, et la réponse revient avec les fichiers réellement présents.
- **Missions** : plusieurs agents travaillent l’un après l’autre, avec validation entre les étapes.

![Mémoire partagée : des réglages communs à tous les projets et une exception pour l’un d’eux](docs/captures/memoire-partagee.png)

![Échanges : une question en attente et une réponse reçue avec ses images](docs/captures/echanges.png)

### Et aussi

- **File d’attente de la carte graphique** : une demande lourde part quand la carte est libre, et la jauge indique le projet et le logiciel qui l’utilisent.
- **Dictée et lecture** : dictée locale avec Whisper, lecture des réponses avec une voix de Windows ou une voix naturelle locale. Les deux modules s’installent sur un clic.
- **Connexions** : outils communs, droits et journal pour Gmail, Apps Script, Search Console, Chrome, SFTP et Git, désactivés tant que le projet n’est pas relié.

Le [guide](docs/guide.md) décrit chaque fonction et ses limites.

## Prérequis

- Windows 11 x64, WebView2 Runtime et .NET Framework 4.8.
- Claude Code ou Codex CLI, en version native, déjà connecté à un compte. Vérifier que `claude --version` ou `codex --version` fonctionne dans un terminal. Les wrappers .cmd seuls ne suffisent pas.
- Facultatif : une carte NVIDIA pour lire la charge graphique, un micro et environ 583 Mo pour la dictée, environ 248 Mo pour la voix naturelle.

## Installer

1. Télécharger le ZIP de la [dernière version](https://github.com/dave-a-ctrl/Atelier-AI/releases/latest) et **l’extraire entièrement** dans un dossier stable, réservé à Atelier AI.
2. Lancer **AtelierAI.exe**. L’exécutable n’est pas signé. Garder les autres fichiers à côté.
3. Choisir **Ajouter**, indiquer le dossier d’un projet, puis **Nouvelle session**.

## Mettre à jour

**Réglages → À propos → Rechercher une mise à jour**, puis **Installer et redémarrer**. L’archive est contrôlée avec l’empreinte SHA-256 donnée par GitHub et la version précédente est conservée dans `Anciennes-versions`, à côté du dossier de l’application. Une version antérieure à la 0.5.0 se remplace à la main. Les données ne sont pas dans le dossier de l’application.

## Confidentialité et limites connues

- Les réglages, la mémoire et les copies restent sur le PC, dans `%LOCALAPPDATA%\AtelierAI`. La recherche de mise à jour ne part que sur un clic, sans compte ni donnée de projet.
- Le texte de la fiche, les messages et les fichiers que le client lit peuvent être transmis au fournisseur choisi. Ne pas mettre de secrets dans les fiches, consignes, rapports et prompts.
- Les copies locales (rendus, tâches, points de restauration) peuvent contenir des données sensibles du projet.
- Les droits accordés dans **Connexions** s’appliquent aux outils d’Atelier AI. Ce n’est pas un bac à sable : une commande lancée par le client dépend des autorisations du client.
- Aucun gain fixe de tokens n’est garanti. Les échanges, les missions, le tri des réglages et les demandes de rapport consomment des tokens.
- La file d’attente, les échanges et la surveillance de sites demandent que la fenêtre reste ouverte.
- Codex en terminal (0.180.0-alpha.5.1, testé le 30 décembre 2026) n’atteint pas l’extension Chrome.
- Les chemins réseau UNC ne sont pas pris en charge. Ouvrir uniquement des projets de confiance.

Le détail est dans [Fichiers et confidentialité](docs/guide.md#fichiers-et-confidentialité).

## Compiler et tester

Depuis PowerShell, à la racine du dépôt :

```powershell
.\build.ps1          # compile dans bin\AtelierAI.exe
.\tests.ps1          # Node.js et Claude Code nécessaires
.\tests.ps1 -Codex   # ajoute Codex
```

- `build.ps1` utilise tar.exe et le compilateur .NET Framework x64. Il télécharge les dépendances épinglées et contrôle leur SHA-256.
- `tests.ps1` utilise des projets temporaires, un programme de simulation et les commandes de version des clients. Les scénarios couvrent aussi un fichier de 101 Mio, une copie altérée, un autre processus, des journaux simulés, la recherche et la fermeture après rapport. Les services Google, HTTPS et Git sont imités localement. Aucune conversation payante n’est lancée. Les groupes indépendants s’exécutent en parallèle.
- Pour ajouter la publication SFTP, installer le paquet npm `ssh2` hors du dépôt et indiquer son dossier : `.\tests.ps1 -Codex -Ssh2 C:\essai\node_modules\ssh2`.
- `install.ps1` archive l’installation du dossier voisin `App` dans `Anciennes-versions`, puis copie la version compilée. Il refuse de s’exécuter si Atelier AI est ouvert. Le bouton de **À propos** le lance et attend la fermeture.
- `package.ps1` prépare dans `paquet` l’archive d’une publication, sans rien publier. Pour que le bouton de mise à jour la trouve, la version GitHub porte l’étiquette `v` suivie du numéro et contient ce ZIP sous son nom d’origine.

## Structure du dépôt

| Emplacement | Contenu |
| --- | --- |
| `src\` | Application, moteur des terminaux et outils des agents, en C# |
| `web\` | Interface : HTML, JavaScript, CSS et icône |
| `tests\` | Tests C# et JavaScript, programme de simulation, serveur SFTP local |
| `docs\` | [Guide détaillé](docs/guide.md) et captures |
| `build.ps1`, `tests.ps1`, `install.ps1`, `package.ps1` | Compiler, tester, installer, préparer l’archive |
| `CHANGELOG.md` | [Historique des versions](CHANGELOG.md) |

Les dossiers `bin`, `deps` et `paquet` sont créés par les scripts et ne sont pas suivis par Git.

## Auteur

Atelier AI est conçu et construit par [Valentin Gaulin](https://github.com/dave-a-ctrl), Technical Artist en visualisation automobile, pour ses propres projets 3D. Le développement se fait avec l’aide de Claude et de Codex.

## Licence

Atelier AI est distribué sous [licence MIT](LICENSE). Le terminal repose sur ConPTY, xterm.js 5.5.0, addon-fit 0.10.0 et WebView2 SDK 1.0.2903.40. Les composants tiers restent soumis à leurs licences respectives, incluses dans l’archive. Les modules de dictée et de voix, téléchargés à part, ont les leurs, citées dans le [guide](docs/guide.md#dictée-et-lecture-à-voix-haute).

Projet indépendant, sans affiliation avec les éditeurs des clients.
