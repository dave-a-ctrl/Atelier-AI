# Atelier AI

Un espace de travail Windows 11 x64 pour passer de **Claude Code** à **Codex CLI** sans ressaisir le contexte du projet. Interface en français, invite de commandes intégrée, une mémoire courte par dossier et des outils adaptés aux projets 3D.

[**Télécharger la version Windows**](https://github.com/dave-a-ctrl/Atelier-AI/releases/latest) · [Signaler un problème](https://github.com/dave-a-ctrl/Atelier-AI/issues)

## Démarrer

1. Installer un client natif et s’y connecter dans un terminal habituel. Vérifier que `claude --version` ou `codex --version` fonctionne. Atelier cherche les exécutables natifs dans le PATH et plusieurs dossiers d’installation habituels. Les wrappers .cmd seuls ne suffisent pas.
2. Extraire entièrement le ZIP dans un emplacement stable et lancer **AtelierAI.exe**. L’exécutable n’est pas signé. Garder les bibliothèques et les fichiers d’interface à côté. WebView2 Runtime et .NET Framework 4.8 sont nécessaires.
3. Choisir **Ajouter**, indiquer le dossier de travail, éventuellement un dossier de rapports distinct, puis ouvrir **Espace du projet**.
4. Dans **Mémoire**, saisir les consignes, le résumé et la prochaine action. Pour un projet existant, ouvrir un rapport et cliquer sur **Utiliser le début comme mémoire**. Relire le texte avant de le transmettre.
5. Sélectionner le client puis **Reprise courte**. Sur un projet vide, démarrer une nouvelle conversation.

## Réduire les répétitions

La reprise courte lance une nouvelle conversation avec une fiche plafonnée à **3 200 caractères**. Le bouton d’aperçu montre son contenu. Les sauts de ligne et guillemets sont normalisés pour la ligne de commande. Les notes privées restent en dehors de la fiche. Le coût total dépend du client, du modèle, des instructions du projet et des fichiers consultés. Aucun gain fixe de tokens n’est garanti.

Pour terminer, attendre que la zone de saisie du client soit vide, puis choisir **Fin de session**. L’assistant reçoit une demande d’écriture de rapport Markdown. Accepter les permissions nécessaires et attendre la confirmation. Le début du bilan alimente le résumé partagé. Les premières lignes sont extraites localement, sans nouvel appel au modèle. Vérifier et corriger la fiche avant la prochaine reprise. Si aucun dossier n’est défini, le rapport est demandé dans `Rapports` sous le projet.

**Reprise avec rapports** propose les 100 derniers fichiers Markdown ou texte, avec le plus récent coché. Jusqu’à 10 chemins peuvent être transmis. **Sessions** retrouve les lancements par date, avec des onglets renommables par double-clic. Lorsqu’un identifiant de session est disponible, il est transmis au client. Sinon le sélecteur natif permet de retrouver la conversation. Les deux clients partagent la fiche et les fichiers, chacun conserve son propre historique.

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

Les états et notifications reposent sur des motifs de texte et un délai de silence de 12 secondes. Ils peuvent être inexacts. Vérifier le terminal avant de fermer un onglet. La jauge de contexte apparaît uniquement si le client affiche un pourcentage reconnu. Les notifications, historiques des captures et brouillons insérés, et la proposition de retrouver les onglets précédents se règlent dans **Options**. Les anciens onglets sont proposés au démarrage sans lancer de requête à votre place.

## Fichiers et confidentialité

- Les réglages, historiques et copies locales résident dans `%LOCALAPPDATA%\AtelierAI` (dossiers Data et Web). Conserver le même chemin d’installation pour les mises à jour. Retirer un projet de la liste conserve ses fichiers et ses données locales.
- Le texte de la fiche, les messages et les fichiers que le client lit peuvent être transmis au fournisseur choisi. Les clients conservent leurs propres réglages et autorisations. Éviter les secrets dans les fiches, consignes, rapports et prompts. Aucun compte GitHub n’est requis pour utiliser Atelier.
- L’historique des images collées et celui des messages insérés via **Rédiger** sont désactivés par défaut. Une fois activés, ils conservent jusqu’à 12 captures et 50 messages par projet. Les captures sont des PNG dans Data\Copies. Désactiver l’option arrête les futures copies.
- **Activité** garde jusqu’à 150 événements par session sur les 32 derniers lancements du projet. La surveillance inclut les changements d’autres logiciels et peut manquer des événements. Elle ne contient pas de différences ligne par ligne.
- **Créer une copie de restauration** copie les fichiers admissibles sous Data\Copies, sans écraser les originaux. Restaurer manuellement les fichiers voulus via **Ouvrir les copies**. Une copie est incomplète si son dossier se termine par .part. Limites de 100 Mo par fichier, 2 Go et 20 000 fichiers. Exclusions des liens, caches, .git, node_modules, DerivedDataCache, Binaries, Saved, Intermediate et autres dossiers listés dans Workspace.cs. Les exclusions personnalisées sont des noms de dossiers séparés par des virgules. Prévoir une autre sauvegarde pour les gros projets. Les copies locales peuvent contenir des données sensibles.
- Les chemins réseau UNC et les raccourcis vers des commandes arbitraires ne sont pas pris en charge. Ouvrir uniquement des projets de confiance.

## Compiler et tester sous Windows

Depuis PowerShell à la racine du dépôt, exécuter `.\build.ps1`. Le script utilise tar.exe, le compilateur .NET Framework x64 et télécharge les dépendances épinglées avec contrôle SHA-256. L’application se trouve dans `bin\AtelierAI.exe`.

Avec Node.js et Claude Code installés, lancer `.\tests.ps1` ou `.\tests.ps1 -Codex` pour inclure Codex. Les tests utilisent des projets temporaires, un programme de simulation et les commandes de version des clients. Aucune conversation payante n’est lancée.

Le terminal repose sur ConPTY, xterm.js 5.5.0, addon-fit 0.10.0 et WebView2 SDK 1.0.2903.40. Les licences des dépendances sont incluses dans l’archive. Projet indépendant, sans affiliation avec les éditeurs des clients.

## Licence

Atelier AI est distribué sous [licence MIT](LICENSE). Les composants tiers restent soumis à leurs licences respectives.
