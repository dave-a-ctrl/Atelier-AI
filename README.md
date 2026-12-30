# Atelier AI

Un espace de travail Windows 11 x64 pour passer de **Claude Code** à **Codex CLI** sans ressaisir le contexte du projet. Interface en français, invite de commandes intégrée, une mémoire courte par dossier et des outils adaptés aux projets 3D.

[**Télécharger la version Windows**](https://github.com/dave-a-ctrl/Atelier-AI/releases/latest) · [Signaler un problème](https://github.com/dave-a-ctrl/Atelier-AI/issues)

## Démarrer

1. Installer un client natif et s’y connecter dans un terminal habituel. Vérifier que `claude --version` ou `codex --version` fonctionne. Atelier cherche les exécutables natifs dans le PATH et plusieurs dossiers d’installation habituels. Les wrappers .cmd seuls ne suffisent pas.
2. Extraire entièrement le ZIP dans un emplacement stable et lancer **AtelierAI.exe**. L’exécutable n’est pas signé. Garder les bibliothèques et les fichiers d’interface à côté. WebView2 Runtime et .NET Framework 4.8 sont nécessaires.
3. Choisir **Ajouter**, indiquer le dossier de travail, éventuellement un dossier de rapports distinct, puis ouvrir **Tableau de bord**.
4. Dans **Mémoire**, vérifier les éléments détectés à partir du rapport le plus récent. Si une ancienne fiche contient déjà tes propres champs, ils restent prioritaires. Utiliser **Réimporter** pour les remplacer explicitement.
5. Sélectionner le client puis **Reprise courte**. Sur un projet vide, démarrer une nouvelle conversation.

## Réduire les répétitions

La reprise courte lance une nouvelle conversation avec une fiche plafonnée à **3 200 caractères**. Le bouton d’aperçu montre son contenu. Les sauts de ligne et guillemets sont normalisés pour la ligne de commande. Les notes privées restent en dehors de la fiche. Le coût total dépend du client, du modèle, des instructions du projet et des fichiers consultés. Aucun gain fixe de tokens n’est garanti.

Pour terminer, attendre que la zone de saisie du client soit vide, puis choisir **Fin de session**. L’assistant reçoit une demande d’écriture de rapport Markdown. Accepter les permissions nécessaires et attendre la confirmation. La fiche en début de bilan alimente les deux premiers niveaux et les accès au projet. L’import est local, sans appel supplémentaire au modèle. Vérifier et corriger la fiche avant la prochaine reprise. Si aucun dossier n’est défini, le rapport est demandé dans `Rapports` sous le projet.

**Reprise avec rapports** propose les 100 derniers fichiers Markdown ou texte, avec le plus récent coché. Jusqu’à 10 chemins peuvent être transmis. **Sessions** retrouve les lancements par date, avec des onglets renommables par double-clic. Lorsqu’un identifiant de session est disponible, il est transmis au client. Sinon le sélecteur natif permet de retrouver la conversation. Les deux clients partagent la fiche et les fichiers, chacun conserve son propre historique.

## Trois niveaux de mémoire

| Niveau | Contenu | Reprise courte |
| --- | --- | --- |
| 1 · Permanente | Consignes personnelles, objectifs, décisions durables | Incluse |
| 2 · Immédiate | État, risques, progression, validations et prochaine étape | Incluse |
| 3 · Archives | Rapports détaillés, accessibles dans Mémoire | Sur demande, via Reprise avec rapports |

À l’ouverture du projet, après **Fin de session** ou avec **Actualiser**, Atelier AI analyse le dernier fichier par date de modification. Les champs modifiés manuellement sont protégés. Cliquer sur la mention sous un champ pour reprendre son actualisation automatique. **Réimporter** remplace les champs de la fiche en conservant les consignes personnelles, les notes privées et les accès manuels. Charger une archive plus ancienne suspend la synchronisation jusqu’à réactivation de la case. Les identifiants de connexion et secrets ne doivent jamais figurer dans les rapports.

Les deux assistants reçoivent le même format de rapport. Le bloc suivant sert d’exemple, avec un champ par ligne.

```text
ATELIER-V1
PERMANENT: Créer une scène produit avec une lumière douce.
ETAT: Deux essais prêts. Vérifier la netteté.
SUITE: Faire valider le cadrage avant le rendu final.
AVANCEMENT: En attente de validation
RENDUS: Rendus
RENDUS: Variantes\Images
LIEN: Scène de travail | Sources\Scene.blend
LIEN: Projet | Demo.uproject
FIN-ATELIER
```

Le détail du rapport vient ensuite. L’analyse se limite aux 64 000 premiers caractères des fichiers de 2 Mo maximum. Les anciens Markdown sont traités au mieux à partir de leurs titres, des chemins entre accents graves et de la fiche séparée par une ligne de trois tirets. Un texte libre sans structure peut nécessiter une saisie manuelle. Relire l’aperçu avant de relancer un client.

**Rendus** propose jusqu’à huit dossiers détectés, en commençant par le premier indiqué. Un dossier choisi manuellement reste prioritaire. **Raccourcis** affiche jusqu’à seize accès détectés en plus des rendus. **Conserver** épingle un accès dans la liste manuelle. Seuls les dossiers et formats de fichier reconnus et existants sur les lecteurs locaux fixes sont retenus, y compris les chemins absolus extérieurs au projet. Les commandes et partages réseau sont ignorés. Un chemin qui passe par une jonction est remplacé par son emplacement réel. Aucun fichier de travail n’est déplacé ou généré par cet import. Les images sont lues pour créer les miniatures à l’ouverture de la galerie.

## Utilisation quotidienne

| Action | Comment faire |
| --- | --- |
| Afficher un fichier ou dossier | Ctrl + clic dans le terminal. Pour un chemin ambigu, sélectionner le texte puis **Voir dans l’Explorateur**. Les chemins relatifs partent du dossier initial de l’onglet. |
| Chercher dans le terminal | Ctrl + F, puis Entrée ou Maj + Entrée. La recherche porte sur les lignes encore en mémoire. |
| Écrire sur plusieurs lignes | Maj + Entrée dans le client, ou **Rédiger** pour préparer un brouillon indépendant par onglet. Ctrl + Entrée dans le brouillon l’insère dans le terminal. Vérifier puis appuyer sur Entrée pour envoyer. |
| Ajouter des fichiers | Déposer depuis l’Explorateur dans la fenêtre. Les chemins sont insérés dans le brouillon. |
| Capture et voix | Win + Maj + S puis Ctrl + V dans le client. Le bouton Dictée utilise Win + H dans le brouillon et dépend des paramètres vocaux Windows. |
| Travailler en parallèle | **Diviser** affiche deux terminaux. Un avertissement signale un autre onglet sur le même projet dans cette fenêtre. |
| Gérer l’affichage | ☰ pour les projets, F11 pour le plein écran, ─ pour la zone de notification. Double-cliquer sur l’icône pour revenir. |
| Retrouver ses outils | **Raccourcis** ouvre un dossier, le dernier .blend ou .uproject par date de modification ou un fichier compatible. **Rendus** montre les 24 dernières images du dossier choisi. |

## Nouveautés de la version 0.3.0

1. **Activité et notifications** suivent les événements enregistrés par le client. Le silence du terminal ne suffit plus à déclarer une tâche terminée. Les demandes d’autorisation peuvent encore être détectées à partir du texte affiché. Vérifier le terminal en cas de doute.
2. **Tableau de bord** réunit avancement, prochaine étape, sessions, rapports, rendus et consommation du projet.
3. **Sauvegardes** crée des points locaux sans les anciens plafonds de taille ou de nombre de fichiers. Les fichiers identiques partagent une copie vérifiée par SHA-256.
4. **Restaurer** remet les fichiers du point choisi à leur emplacement après confirmation et sauvegarde de sécurité. Les fichiers ajoutés depuis restent en place. Fermer les logiciels qui modifient le projet. Prévoir de la place pour les copies et les fichiers temporaires.
5. **Historique** permet de parcourir et de rechercher les messages utilisateur et assistant disponibles dans les journaux locaux Claude Code et Codex, au-delà du défilement du terminal. Les appels d’outils bruts et raisonnements internes sont exclus. La recherche est locale. Les échanges supprimés, non journalisés ou de format incompatible sont indisponibles.
6. **Conflits** signale les autres onglets et les processus Claude, Codex ou Atelier AI détectés par Windows sur le même dossier. Un processus sans accès ouvert sur ce dossier précis peut échapper au contrôle.
7. **Rapport à la fermeture** propose de demander un rapport avant de quitter. Dans **Réglages**, activer la demande automatique pour les sessions disponibles. Cette option est désactivée par défaut car elle peut consommer des tokens. Laisser la saisie du client vide, accepter les autorisations et attendre l’enregistrement du rapport et la fin de réponse. Si le signal manque, vérifier le rapport avant de fermer manuellement.
8. **Consommation** affiche les compteurs d’entrée, de sortie et de cache communiqués par le client. Ils ne constituent pas une facture. Si plusieurs journaux peuvent correspondre à un onglet, le suivi peut rester indisponible.

**Réglages → À propos** indique la version, la licence, les composants, le dossier des données et le lien GitHub. Les notifications, historiques des captures et brouillons insérés et la proposition de retrouver les onglets précédents se règlent aussi dans **Réglages**.

## Déplacer un projet

1. Fermer les onglets du projet, puis déplacer son dossier avec l’Explorateur Windows. Atelier AI ne déplace aucun fichier.
2. Sélectionner le projet, puis **Modifier le projet** et **Changer l’emplacement**. Indiquer le nouveau dossier, vérifier les chemins affichés et confirmer.

La mémoire, les sessions, les raccourcis et les copies locales restent liés au projet. Le dossier des rapports suit s’il a bougé avec lui, sinon il faut le choisir. Ne pas retirer le projet de la liste pour l’ajouter de nouveau : sa mémoire resterait liée à l’ancien chemin.

Claude Code et Codex rangent leurs conversations par dossier de travail. Après un déplacement, une ancienne conversation peut être introuvable. Utiliser alors **Reprise courte**.

## Fichiers et confidentialité

- Les réglages, historiques et copies locales résident dans `%LOCALAPPDATA%\AtelierAI` (dossiers Data et Web). Ils ne dépendent pas du dossier d’installation : l’application peut être déplacée. Une seule fenêtre Atelier AI à la fois, car deux programmes ouverts écraseraient leurs mémoires. L’application refuse donc de s’ouvrir deux fois, mais les versions antérieures à 0.3.0 ne font pas cette vérification. Retirer un projet de la liste conserve ses fichiers et ses données locales.
- Le texte de la fiche, les messages et les fichiers que le client lit peuvent être transmis au fournisseur choisi. Les clients conservent leurs propres réglages et autorisations. Éviter les secrets dans les fiches, consignes, rapports et prompts. Aucun compte GitHub n’est requis pour utiliser Atelier.
- L’historique des images collées et celui des messages insérés via **Rédiger** sont désactivés par défaut. Une fois activés, ils conservent jusqu’à 12 captures et 50 messages par projet. Les captures sont des PNG dans Data\Copies. Désactiver l’option arrête les futures copies.
- **Activité** garde jusqu’à 150 événements par session sur les 32 derniers lancements du projet. La surveillance inclut les changements d’autres logiciels et peut manquer des événements. Elle ne contient pas de différences ligne par ligne.
- Les points de restauration sont conservés dans Data\Copies. Les anciennes copies restent accessibles manuellement. Exclusions des liens, caches, .git, node_modules, DerivedDataCache, Binaries, Saved, Intermediate et autres dossiers listés dans Workspace.cs. Les exclusions personnalisées sont des noms de dossiers séparés par des virgules. Prévoir une autre sauvegarde pour les gros projets. Les copies locales peuvent contenir des données sensibles.
- Les chemins réseau UNC et les raccourcis vers des commandes arbitraires ne sont pas pris en charge. Ouvrir uniquement des projets de confiance.

## Compiler et tester sous Windows

Depuis PowerShell à la racine du dépôt, exécuter `.\build.ps1`. Le script utilise tar.exe, le compilateur .NET Framework x64 et télécharge les dépendances épinglées avec contrôle SHA-256. L’application se trouve dans `bin\AtelierAI.exe`.

Avec Node.js et Claude Code installés, lancer `.\tests.ps1` ou `.\tests.ps1 -Codex` pour inclure Codex. Les tests utilisent des projets temporaires, un programme de simulation et les commandes de version des clients. Les scénarios couvrent aussi un fichier de 101 Mio, une copie altérée, un autre processus, des journaux simulés, la recherche et la fermeture après rapport. Aucune conversation payante n’est lancée.

Le terminal repose sur ConPTY, xterm.js 5.5.0, addon-fit 0.10.0 et WebView2 SDK 1.0.2903.40. Les licences des dépendances sont incluses dans l’archive. Projet indépendant, sans affiliation avec les éditeurs des clients.

## Licence

Atelier AI est distribué sous [licence MIT](LICENSE). Les composants tiers restent soumis à leurs licences respectives.
