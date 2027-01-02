# Guide d’utilisation d’Atelier AI

Ce guide décrit la version 0.17.0. Pour une présentation rapide, voir le [README](../README.md). Pour savoir quand une fonction est apparue, voir l’[historique des versions](../CHANGELOG.md).

**Sommaire**

1. [Premiers pas](#premiers-pas)
2. [Se repérer dans la fenêtre](#se-repérer-dans-la-fenêtre)
3. [Reprendre un projet](#reprendre-un-projet)
4. [Trois niveaux de mémoire](#trois-niveaux-de-mémoire)
5. [Utilisation quotidienne](#utilisation-quotidienne)
6. [Rendus et notes sur une image](#rendus-et-notes-sur-une-image)
7. [Décisions, tâches et retour arrière](#décisions-tâches-et-retour-arrière)
8. [Dictée et lecture à voix haute](#dictée-et-lecture-à-voix-haute)
9. [Carte graphique et file d’attente](#carte-graphique-et-file-dattente)
10. [Missions](#missions)
11. [Échanges entre projets](#échanges-entre-projets)
12. [Mémoire partagée](#mémoire-partagée)
13. [Connexions et services](#connexions-et-services)
14. [Sauvegardes, historique et consommation](#sauvegardes-historique-et-consommation)
15. [Fermer, rouvrir, mettre à jour](#fermer-rouvrir-mettre-à-jour)
16. [Déplacer un projet](#déplacer-un-projet)
17. [Fichiers et confidentialité](#fichiers-et-confidentialité)

## Premiers pas

1. Installer un client natif, Claude Code ou Codex CLI, et s’y connecter dans un terminal habituel. Vérifier que `claude --version` ou `codex --version` fonctionne. Atelier AI cherche les exécutables natifs dans le PATH et plusieurs dossiers d’installation habituels. Les wrappers .cmd seuls ne suffisent pas.
2. Extraire entièrement le ZIP dans un emplacement stable et lancer **AtelierAI.exe**. Garder les bibliothèques et les fichiers d’interface à côté.
3. Choisir **Ajouter**, indiquer le dossier de travail, éventuellement un dossier de rapports distinct, puis ouvrir **Tableau de bord**.
4. Dans **Mémoire**, vérifier les éléments détectés à partir du rapport le plus récent. Si une ancienne fiche contient déjà des champs saisis à la main, ils restent prioritaires. Utiliser **Réimporter** pour les remplacer explicitement.
5. Choisir **Nouvelle session**, le client, puis **Reprise courte**. Sur un projet vide, démarrer une nouvelle conversation.

## Se repérer dans la fenêtre

![Vue d’ensemble : une carte par conversation, avec la demande, la réponse ou la question en attente, et les derniers rendus](captures/vue-d-ensemble.png)

La colonne de gauche montre les décisions à prendre, puis les projets récents avec leur état. Le projet affiché est toujours celui de l’onglet. Ses pages (Session, Rendus, Tâches, Mémoire, Tableau de bord, Plus) s’ouvrent à la place du terminal ; Échap y revient. Dans **Réglages**, un bouton remet l’ancienne présentation, avec les mêmes sessions et la même mémoire.

| Pastille | Signification |
| --- | --- |
| Orange | Une réponse est attendue |
| Bleu qui bat | Le client travaille |
| Violet | Le client a répondu, un de ses sous-agents travaille encore |
| Vert plein | Une réponse est à lire |
| Cercle vert | Session ouverte |
| Cercle gris | Aucune session |

**Vue d’ensemble**, à gauche des onglets, réunit toutes les conversations ouvertes sur une page. Chaque carte donne l’état, **Ta demande**, puis **En train de faire**, **Ce qui a été fait** ou **Attend ta réponse**, la fin de la console, l’avancement du projet et ses quatre derniers rendus. Un clic sur la carte ouvre la conversation, un clic sur une image l’ouvre dans **Rendus**. La colonne de droite réunit ce qui attend une décision, les réponses à lire et les dernières alertes depuis l’ouverture de l’application. **Lu** marque une réponse comme lue sans ouvrir la conversation.

Atelier AI joue ses propres sons, sans notification Windows : un quand une tâche est terminée, un autre quand une validation est attendue. Quand un client délègue à des sous-agents, le son arrive une seule fois, après la réponse finale. Un sous-agent sans activité pendant 30 minutes n’est plus attendu. Un badge sur l’onglet compte les réponses pas encore vues. Volume, écoute et coupure se règlent dans **Réglages**.

Claude Code et Codex indiquent eux-mêmes s’ils travaillent, attendent une réponse ou ont fini. Si un client ne donne pas son état, Atelier AI revient aux journaux et au texte affiché. Vérifier le terminal en cas de doute.

## Reprendre un projet

La **Reprise courte** lance une nouvelle conversation avec une fiche plafonnée à **3 200 caractères**. **Aperçu de la reprise** montre son contenu. Les sauts de ligne et guillemets sont normalisés pour la ligne de commande. Les notes privées restent en dehors de la fiche. Le coût total dépend du client, du modèle, des instructions du projet et des fichiers consultés. Aucun gain fixe de tokens n’est garanti.

Pour terminer, attendre que la zone de saisie du client soit vide, puis choisir **Fin de session**. L’assistant reçoit une demande d’écriture de rapport Markdown. Accepter les permissions nécessaires et attendre la confirmation. La fiche en début de bilan alimente les deux premiers niveaux de mémoire et les accès au projet. L’import est local, sans appel supplémentaire au modèle. Vérifier et corriger la fiche avant la prochaine reprise. Si aucun dossier n’est défini, le rapport est demandé dans `Rapports` sous le projet.

**Reprise avec rapports** propose les 100 derniers fichiers Markdown ou texte, avec le plus récent coché. Jusqu’à 10 chemins peuvent être transmis. **Lire**, à côté de chaque fichier, ouvre un rapport sans démarrer de client.

**Sessions** retrouve les lancements par date, avec des onglets renommables par double-clic. Lorsqu’un identifiant de session est disponible, il est transmis au client. Sinon le sélecteur natif permet de retrouver la conversation. Les deux clients partagent la fiche et les fichiers, chacun conserve son propre historique.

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

**Rendus** propose jusqu’à huit dossiers détectés, en commençant par le premier indiqué, après les dossiers datés de `Rendus_a_voir`. Un dossier choisi manuellement reste affiché jusqu’à la prochaine livraison datée. **Raccourcis** affiche jusqu’à seize accès détectés en plus des rendus. **Conserver** épingle un accès dans la liste manuelle. Seuls les dossiers et formats de fichier reconnus et existants sur les lecteurs locaux fixes sont retenus, y compris les chemins absolus extérieurs au projet. Les commandes et partages réseau sont ignorés. Un chemin qui passe par une jonction est remplacé par son emplacement réel. Aucun fichier de travail n’est déplacé ou généré par cet import. Les images sont lues pour créer les miniatures à l’ouverture de la galerie.

## Utilisation quotidienne

![Session ouverte : le terminal au centre, les projets et la carte graphique à gauche, les pages du projet en haut](captures/session.png)

| Action | Comment faire |
| --- | --- |
| Afficher un fichier ou dossier | Ctrl + clic dans le terminal, même si le chemin passe sur plusieurs lignes ou se trouve dans un tableau. Pour un chemin ambigu, sélectionner le texte puis **Voir dans l’Explorateur**. Les chemins relatifs partent du dossier initial de l’onglet. |
| Voir une image citée | Poser la souris sur son chemin dans le terminal (JPEG, PNG, BMP ou GIF). |
| Ouvrir une adresse web | Ctrl + clic sur une adresse `https://`, `http://` ou `www.`. |
| Chercher dans le terminal | Ctrl + F, puis Entrée ou Maj + Entrée. La recherche porte sur les lignes encore en mémoire. |
| Écrire sur plusieurs lignes | Maj + Entrée dans le client. |
| Ajouter des fichiers | Déposer depuis l’Explorateur dans la fenêtre. Les chemins s’écrivent dans la console, sans être envoyés. |
| Joindre une capture | Win + Maj + S puis Ctrl + V dans le client. |
| Dicter | **Dictée**, en bas de la session, ou Ctrl + Maj + D. |
| Écouter la dernière réponse | **Écouter**, en bas de la session. |
| Changer d’onglet | Ctrl + Tab et Ctrl + Maj + Tab. Glisser un onglet pour le déplacer : l’ordre est conservé. |
| Travailler en parallèle | **Diviser** affiche deux terminaux. Un avertissement signale un autre onglet sur le même projet dans cette fenêtre. |
| Gérer l’affichage | ☰ pour les projets, F11 pour le plein écran, ─ pour la zone de notification. Double-cliquer sur l’icône pour revenir. |
| Agir sur un projet | Clic droit dans la liste : reprendre avec un client, ouvrir ses pages ou son dossier, favori, modifier, retirer de la liste. La touche Suppr retire aussi le projet sélectionné. Ses fichiers et sa mémoire restent sur le disque. Un projet dont des onglets sont ouverts ne peut pas être retiré. |
| Retrouver ses outils | **Raccourcis** ouvre un dossier, le dernier .blend ou .uproject par date de modification ou un fichier compatible. |
| Prendre des notes | **Notes** ouvre les notes privées du projet à côté du terminal. Elles ne sont jamais transmises aux agents. |

Tout ce que l’application écrit pour l’utilisateur (prompts, chemins, fichiers déposés, dictée, notes sur une image) va dans la console sans être envoyé. Si le client attend une validation, le texte patiente jusqu’à la réponse.

**Conflits** signale les autres onglets et les processus Claude, Codex ou Atelier AI détectés par Windows sur le même dossier. Un processus sans accès ouvert sur ce dossier précis peut échapper au contrôle.

## Rendus et notes sur une image

![Trois notes numérotées sur un rendu : deux zones entourées et une flèche, chacune avec son texte](captures/annoter-un-rendu.png)

**Rendus** montre une grande image, ses variantes et les autres vues du dossier. Les fichiers de même nom sont regroupés, sans leur numéro `v01`, et une suite d’au moins huit images numérotées compte comme un film. Les flèches changent d’image, un curseur compare deux variantes, et un rendu à juger s’accepte ou se refuse sur place. Les 1 500 images les plus récentes sont lues.

**Zoom** : la molette zoome là où pointe la souris, un glisser déplace l’image, un double-clic passe à 100 % puis revient à l’image entière. Touches **+**, **-** et **0**. **Agrandir** masque le reste de la page. L’original est lu dès le premier zoom, jusqu’à 8 192 pixels de côté, et affiché en JPEG de haute qualité : pour juger un détail au pixel près, ouvrir le fichier.

**Annoter** : entourer une zone, tracer une flèche ou dessiner au crayon, en quatre couleurs et deux épaisseurs. Un champ s’ouvre pour écrire ou dicter une note, affichée et numérotée à côté de la zone. Un clic sur la note ou dans la zone la rouvre. Le bouton droit déplace l’image zoomée, Ctrl + Z retire le dernier trait, Échap quitte sans effacer. Un dessin non envoyé est gardé jusqu’à la fermeture de l’application.

**Envoyer dans la discussion** joint une copie annotée (JPEG, 2560 pixels au plus) dans la console de la conversation choisie, avec le chemin de l’original et chaque note suivie de sa position en pourcentage de l’image. Rien ne part sans la touche Entrée. L’original n’est jamais modifié. Les 60 dernières copies de chaque projet restent sur le PC, dans les données de l’application.

**Livraisons datées** : si le projet contient un dossier `Rendus_a_voir`, ses sous-dossiers nommés `AAAA-MM-JJ_HHhMM_Agent_Sujet` arrivent en tête, le plus récent d’abord, et celui-ci s’ouvre tout seul. La liste se met à jour toutes les 15 secondes quand la page est ouverte. Les images y sont rangées par nom, donc la 01 en premier.

## Décisions, tâches et retour arrière

![Comparaison d’un rendu avant et après, avec un curseur entre les deux images](captures/decisions-avant-apres.png)

**Décisions** réunit les demandes de validation des clients, les opérations bloquées, les choix de réglages, les échanges à revoir et les rendus sur lesquels un agent demande un avis, tous projets confondus.

- **Validations** : la question du client est affichée telle quelle, avec le projet, la demande d’origine et ce que change chaque réponse. « Accepter une fois » et « Refuser » n’apparaissent que pour une question simple, et la réponse ne part que si la question n’a pas changé. Sinon, ouvrir l’onglet.
- **Rendus à juger** : une image créée par une tâche reste dans **Rendus**, où elle peut être acceptée ou refusée. Elle n’arrive dans **Décisions** que si un agent relié le demande avec l’outil `atelier_choix`. Un clic superpose la nouvelle image et la précédente, ou la plus proche du même dossier. Les formats PNG, JPEG, BMP et GIF sont reconnus. **Annoter dans Rendus** ouvre la même image pour y écrire des notes.
- **Tâches** liste ce que chaque demande a créé, modifié ou supprimé. « Tout annuler » remet les fichiers dans leur état d’avant, ou aucun si l’un d’eux est utilisé par un logiciel. Ce qui est remplacé ou retiré est d’abord copié, et l’annulation se reprend pendant 14 jours.
- **Précautions** : un fichier modifié depuis la tâche, ou peut-être antérieur à elle, n’est jamais touché sans être coché. Fermer Unreal et Blender avant d’annuler : un logiciel qui a gardé un fichier en mémoire peut l’enregistrer de nouveau.
- **Limites** : la liste montre tout ce qui a changé dans le dossier pendant la tâche, y compris par un autre logiciel. Sans la « Protection complète » du projet, les fichiers de plus de 200 Mo et ce qui dépasse 3 Go n’ont pas de copie d’avant et ne peuvent pas être remis. Les dossiers ignorés (Git, caches, Binaries, Saved…) et les rapports ne sont pas suivis. Une annulation ne concerne que les fichiers, pas ce qui a été publié en ligne.
- **Espace disque** : 30 tâches ou 14 jours au plus par projet, environ 6 Go sans la protection complète, sur le disque du profil Windows. Les copies s’arrêtent s’il reste moins de 10 Go libres.

## Dictée et lecture à voix haute

**Dictée** enregistre le micro choisi dans Windows, puis [Whisper](https://github.com/ggml-org/whisper.cpp) écrit le texte avec sa ponctuation dans la console de l’onglet. Parler, choisir **Terminer**, relire, puis envoyer avec Entrée.

- **Installer la dictée** télécharge environ 583 Mo depuis GitHub et Hugging Face dans `%LOCALAPPDATA%\AtelierAI\Dictee` ; chaque fichier est contrôlé par son empreinte. Ensuite, aucune connexion n’est utilisée.
- Le son n’est écrit sur le disque que le temps d’être transcrit, puis il est effacé. Le calcul se fait sur le processeur, pas sur la carte graphique : environ 4 secondes après une phrase, 5 à 8 si un rendu occupe déjà tout le processeur. Une longue dictée s’écrit par blocs de moins de 30 secondes, 15 minutes au plus.
- **Réglages > Dictée** garde une liste de mots de métier. Les noms des projets et de leurs agents y sont ajoutés au moment de dicter.

**Écouter** lit la dernière réponse de l’onglet, avec une voix française de Windows ou une voix naturelle (Estelle, Paul ou Véra). Un panneau montre le texte et surligne la phrase en cours ; un clic sur une phrase y va. **Pause**, phrase précédente ou suivante, vitesse de 1 à 2,5×. La lecture continue si l’on change d’onglet et s’arrête au lancement d’une dictée. Un chemin est dit par son dernier nom, un tableau ligne par ligne, un bloc de code est seulement annoncé.

- **Installer la voix naturelle** télécharge environ 248 Mo depuis GitHub et Hugging Face dans `%LOCALAPPDATA%\AtelierAI\Voix` ; chaque fichier est contrôlé par son empreinte. Ensuite, la lecture se fait sur le PC et le programme de la voix n’a pas accès à Internet. Il ne tourne que le temps de préparer chaque phrase.

Licences de ces composants, qui ne sont pas inclus dans l’archive de l’application : whisper.cpp et le modèle Whisper large-v3-turbo d’OpenAI, MIT ; programme [Pocket TTS](https://github.com/kyutai-labs/pocket-tts) de Kyutai, MIT ; modèle [pocket-tts-without-voice-cloning](https://huggingface.co/kyutai/pocket-tts-without-voice-cloning) de Kyutai, CC BY 4.0 ; voix Estelle, CC0 ; voix Paul et Véra issues du corpus VCTK, CC BY 4.0.

## Carte graphique et file d’attente

En bas à gauche, une jauge donne l’utilisation mesurée de la carte, en moyenne sur 15 secondes, le projet et le logiciel qui l’utilisent, puis l’état de la file. La lecture est locale et n’arrête ni ne ralentit aucun programme. L’utilisation et la file peuvent différer : la vue d’un Unreal laissé ouvert occupe la carte sans retenir la file.

**File d’attente** : écrire une demande lourde, choisir l’onglet Claude ou Codex, et Atelier AI l’envoie quand la carte est libre depuis deux minutes. Une seule tâche part à la fois. Il est possible de fixer une heure de départ, d’attendre la fermeture des logiciels 3D, de lancer sans attendre ou de retirer la demande. Le message automatique envoyé quand la carte se libère précise qu’il ne vaut pas accord de l’utilisateur.

- **Ce qui retient une demande** : l’utilisation d’Unreal, Blender ou d’un autre logiciel 3D dans les 10 dernières minutes (réglable), un rendu en arrière-plan, une carte à plus de 30 % ou dont la mémoire est presque pleine, un onglet qui travaille, attend une validation ou contient un texte commencé. La raison est toujours affichée.
- **Unreal laissé ouvert** : après 10 minutes sans l’utiliser (réglable), la charge de sa vue temps réel ne compte plus. Un rendu Movie Render Queue, un autre programme qui dépasse 30 % ou une mémoire presque pleine retiennent toujours la file.
- **Unreal ouvert par un script** : il retient la file tant que son journal avance, puis 5 minutes après la dernière ligne utile. Un Unreal ouvert à la main retient aussi la file quand un agent s’en sert par le serveur MCP d’Unreal.
- **Agents des projets reliés** : l’outil `atelier_carte` leur demande de réserver la carte avant un rendu ou un calcul lourd. Si elle est prise, ils terminent leur tour et Atelier AI les relance à leur tour. C’est une consigne : une commande lancée sans la demander n’est pas bloquée.
- **Nettoyage** : une demande terminée disparaît au bout d’une heure, une demande à revoir au bout d’un jour. Une demande d’agent est retirée si son onglet reste fermé dix minutes.
- **Limites** : la fenêtre doit rester ouverte, même réduite. La charge n’est lue que sur une carte NVIDIA ; sans elle, seuls les logiciels ouverts comptent. Une tâche déjà partie n’est pas interrompue. Un calcul long lancé à la main dans Unreal sans fenêtre de rendu, ou un calcul muet pendant plus de 5 minutes, n’est pas reconnu : cocher alors « Attendre aussi que les logiciels 3D soient fermés ». Si le journal d’un Unreal ouvert par un script est illisible, la file attend tant que la carte dépasse 30 %. Un agent qui pilote Unreal par un autre moyen que MCP n’est pas vu. Une option empêche la mise en veille du PC tant que la file n’est pas vide.

## Missions

Une mission est un objectif, puis des agents qui travaillent l’un après l’autre. Chaque étape ouvre son propre onglet, en arrière-plan, et reçoit l’objectif, sa fiche d’agent, la consigne et le rapport de l’étape précédente. Les agents proposés sont ceux du projet et du profil Windows, au format Claude ou Codex. Une **étape libre** n’a pas de fiche, seulement une consigne.

- **Validation** : par défaut, la chaîne s’arrête après chaque étape. **Décisions** montre le bilan et la suite proposée : accepter, demander une correction au même agent ou faire relire. Décocher **Je valide avant la suite** pour enchaîner.
- **Relecture croisée** : Claude relit le travail de Codex, ou l’inverse, seulement à la demande. La consigne est en lecture seule. Les relectures vont dans le sous-dossier `Relectures` des rapports. Le bouton existe aussi dans le détail d’une tâche.
- **Passage de relais** : si un client s’arrête, atteint sa limite d’utilisation ou si son onglet est fermé, **Continuer avec** l’autre client reprend l’étape, avec les mêmes rapports et l’état réel des fichiers.
- **Plafond** : chaque mission a une limite en tokens neufs, sans la relecture du cache, sous-agents compris. Le client ne donne son compte qu’à la fin de chaque réponse : un dépassement est normal. Au plafond, la mission se met en pause et le client est interrompu. Une commande en cours n’est jamais coupée.
- **Carte graphique** : une étape peut attendre que la carte soit libre, et garde sa place dans la file pendant son travail.

Une mission demande les mêmes permissions qu’une session ordinaire. Elle ne publie rien. Une seule mission à la fois par projet, 12 étapes au plus. Une mission dont l’onglet a été fermé reste dans **Missions**, sans alerte.

## Échanges entre projets

![Page Échanges : une question en attente et une question dont la réponse est revenue avec deux images](captures/echanges.png)

Une conversation peut demander une information à un autre projet, par exemple les chemins de ses dernières images. Elle le fait par l’outil `atelier_projets`, si son projet est relié dans **Connexions**, ou à la main depuis la page **Échanges**. La question est envoyée à la dernière conversation ouverte du projet interrogé dès qu’elle est au repos, puis sa réponse revient avec la liste des fichiers réellement présents. Si aucune conversation n’est ouverte, un bouton propose de l’ouvrir.

- Chaque question et chaque réponse consomment des tokens des deux côtés.
- L’agent interrogé reçoit la consigne de répondre en lecture seule ; c’est une consigne, ses permissions habituelles restent la vraie barrière. Il ne peut pas poser lui-même une question pendant qu’il répond.
- Une seule question à la fois vers un même projet, 12 par heure et par projet.
- Une réponse sans sa marque attend une relecture. Une question restée sans réponse arrive dans **Décisions** et peut être posée de nouveau.
- Les questions des agents peuvent être soumises à un accord, ou coupées. La fenêtre doit rester ouverte.
- L’application vérifie que Claude Code a pris chaque message qu’elle écrit, et prévient sinon. Codex ne dit pas s’il a pris un message.

## Mémoire partagée

![Mémoire partagée : des réglages communs, une exception pour un projet et une valeur différente signalée](captures/memoire-partagee.png)

Cette page réunit les réglages retenus, les choix proposés et la recherche dans les rapports de tous les projets. La recherche porte sur les mots, sans modèle, sur le PC, et donne la date et la source. L’onglet **Mémoire** d’un projet ne concerne que ce projet.

- **Proposer des choix** : Claude ou Codex lit les passages trouvés et propose pour chaque réglage une à quatre valeurs, valables partout ou propres à un projet, avec une valeur conseillée. Il travaille en arrière-plan, sans outil ni accès aux fichiers, et ne reçoit que les passages. Leur nombre et une estimation des tokens sont affichés avant. **Arrêter** l’interrompt, fermer l’application aussi.
- **Décision** : rien n’est retenu sans un clic. **Retenir les conseils sûrs** ne prend que les valeurs communes que rien ne contredit et dont la citation a été retrouvée. Une valeur peut être retenue, réécrite, limitée à un projet, écartée ou changée. Un nouveau tri remplace les propositions en attente, jamais les réglages retenus.
- **Sources** : chaque valeur cite un rapport. L’application signale la citation qu’elle ne retrouve pas dans le fichier. Une citation retrouvée prouve que la phrase existe, pas que le réglage est bon.
- **Exceptions** : un réglage commun peut avoir une autre valeur pour un projet. Quand les rapports donnent une autre valeur propre à un projet, la page le signale et propose d’en faire une exception.
- **Usage par les agents** : l’outil `atelier_memoire` rend d’abord les réglages retenus, pour les projets reliés dans **Connexions**. Un agent relié reçoit la consigne de demander avant d’appliquer un réglage commun contraire à une décision écrite de son projet. C’est une consigne, pas un blocage. La page liste les projets non reliés ; pour eux, utiliser **Copier** ou **Mettre dans le message**.
- **Dossiers cherchés en plus** : ajoute un dossier hors des projets. Seuls ses fichiers `.md` sont lus, sur six niveaux, sans les archives ni les sauvegardes.
- **Limites du tri** : environ 110 000 caractères par tri, les passages les plus récents d’abord, et 15 choix au plus. Un seul tri à la fois, arrêté après 15 minutes.

## Connexions et services

Rien ne change pour un projet tant que **Connexions → Relier ce projet** n’est pas activé. Un projet relié donne à ses nouvelles sessions Claude Code et Codex des outils communs, le journal des opérations, les droits accordés et les profils d’agents du projet. Les réglages des deux clients ne sont pas modifiés.

| Rubrique | Utilité |
| --- | --- |
| **Connexions** | Une ligne par service : identité, lecture vérifiée, écriture autorisée, écriture testée, dernier contrôle et dernier échec. **Tester** lit seulement. **Test réel** demande au client d’ouvrir une page dans Chrome et consomme des tokens. |
| **Autorisations** | Droits par client, service, cible et action (lecture, modification, publication, envoi), avec durée et révocation immédiate. |
| **Opérations** | Journal préparé, simulé, publié, vérifié, bloqué, avec date, agent, cible et preuve. Une opération simulée ne peut pas devenir « vérifiée ». Autoriser prépare le message de reprise dans le bon onglet. |
| **Publication** | Copies des fichiers en ligne avant remplacement, captures FR et EN dans un navigateur isolé, mesures Search Console. |
| **Surveillance** | Contrôle d’adresses HTTPS avec fréquence, plage horaire, fuseau et pause. Une alerte par panne, puis le rétablissement. |
| **Suivi** | Tous les projets, leurs agents, blocages, dernières vérifications et rapports. |

### Mise en route

1. Dans **Connexions**, choisir **Relier ce projet**, remplir les parties utiles, puis **Enregistrer**. Ouvrir une nouvelle session : les onglets déjà ouverts gardent leur configuration.
2. **Chrome** : installer l’extension du client dans le profil voulu et activer Chrome pour le projet. Les sites autorisés se règlent dans l’extension.
3. **Google** : créer un identifiant OAuth « Application de bureau » dans Google Cloud, avec les API Gmail, Apps Script et Search Console. Si l’application OAuth reste en mode test, Google peut demander une reconnexion au bout de 7 jours.
4. **OVH** : créer une clé SSH hors du projet, puis comparer l’empreinte lue avec celle publiée par l’hébergeur avant de l’enregistrer.
5. **Codex** : ouvrir `/hooks` une fois et approuver le contrôle des fichiers réservés. Sans cette approbation, il ne s’exécute pas.

### Limites à connaître

- Les droits s’appliquent aux outils Atelier. Une commande que le client lance lui-même dans son terminal, ou une action directe dans Chrome, dépend des autorisations du client et de l’extension. Ce n’est pas un bac à sable.
- La réservation des fichiers couvre les outils d’écriture des clients, pas les écritures faites par une commande du terminal. Dans Codex, elle est inactive si le dossier d’installation contient une espace.
- Codex en terminal (0.180.0-alpha.5.1, testé le 30 décembre 2026) n’atteint pas l’extension Chrome, même avec l’application ChatGPT ouverte. Atelier AI affiche alors « Liaison indisponible ». Utiliser Claude Code pour les tâches Chrome.
- L’API Gmail ne donne pas accès aux deux menus de signature par défaut. Ils se règlent dans Chrome.
- La surveillance s’arrête quand Atelier AI est fermé.
- Search Console publie ses données avec retard et n’affiche pas toutes les requêtes.
- La configuration, les droits et le journal sont dans `%LOCALAPPDATA%\AtelierAI\Data\Partage`. Les jetons Google sont dans le coffre d’identifiants Windows. Les valeurs qui ressemblent à un secret sont masquées avant écriture, sans garantie de tout reconnaître.

## Sauvegardes, historique et consommation

- **Sauvegardes** crée des points de restauration locaux. Les fichiers identiques partagent une copie vérifiée par SHA-256. **Restaurer** remet les fichiers du point choisi à leur emplacement après confirmation et sauvegarde de sécurité. Les fichiers ajoutés depuis restent en place. Fermer les logiciels qui modifient le projet. Prévoir de la place pour les copies et les fichiers temporaires.
- **Historique** permet de parcourir et de rechercher les messages utilisateur et assistant disponibles dans les journaux locaux Claude Code et Codex, au-delà du défilement du terminal. Les appels d’outils bruts et raisonnements internes sont exclus. La recherche est locale. Les échanges supprimés, non journalisés ou de format incompatible sont indisponibles.
- **Consommation** affiche les compteurs d’entrée, de sortie et de cache communiqués par le client. Ils ne constituent pas une facture. Si plusieurs journaux peuvent correspondre à un onglet, le suivi peut rester indisponible.
- **Copies de la mémoire**, dans **Réglages** : la mémoire des projets, les notes, les raccourcis et les réglages sont copiés pendant le travail et à la fermeture, avec une copie par jour sur 14 jours. Si la mémoire est abîmée au démarrage, la dernière copie est reprise et signalée en bas de la fenêtre.
- **Journal d’erreurs**, dans **Réglages** : les erreurs d’Atelier AI sur ce PC, sans texte de conversation ni envoi.

## Fermer, rouvrir, mettre à jour

- **Fermer la fenêtre, laisser travailler** garde Claude et Codex au travail. À la réouverture, chaque onglet revient avec son nom, sa place, son écran et les réponses arrivées entre-temps. Une demande de validation attend le retour. Il en va de même pendant une mise à jour ou après une panne de l’affichage. Éteindre le PC ou fermer la session Windows arrête les clients. **Tout arrêter** les ferme.
- **Rapport à la fermeture** propose de demander un rapport avant de quitter. Dans **Réglages**, activer la demande automatique pour les sessions disponibles. Cette option est désactivée par défaut car elle peut consommer des tokens. Laisser la saisie du client vide, accepter les autorisations et attendre l’enregistrement du rapport et la fin de réponse. Si le signal manque, vérifier le rapport avant de fermer manuellement.
- **Mise à jour** : **Réglages → À propos → Rechercher une mise à jour** compare la version installée à la dernière publiée sur GitHub, et à celle compilée dans le dossier voisin `Source\bin` s’il existe. **Installer et redémarrer** vérifie l’archive avec l’empreinte SHA-256 donnée par GitHub, ferme les onglets comme en quittant, archive la version actuelle dans `Anciennes-versions`, à côté du dossier de l’application, puis rouvre Atelier AI. Atelier AI doit être seul dans son dossier. Une version antérieure à la 0.5.0 se remplace à la main.
- **Réglages → À propos** indique aussi la version, ses nouveautés, la licence, les composants, le dossier des données et le lien GitHub.

## Déplacer un projet

1. Fermer les onglets du projet, puis déplacer son dossier avec l’Explorateur Windows. Atelier AI ne déplace aucun fichier.
2. Sélectionner le projet, puis **Modifier le projet** et **Changer l’emplacement**. Indiquer le nouveau dossier, vérifier les chemins affichés et confirmer.

La mémoire, les sessions, les raccourcis et les copies locales restent liés au projet. Le dossier des rapports suit s’il a bougé avec lui, sinon il faut le choisir. Ne pas retirer le projet de la liste pour l’ajouter de nouveau : sa mémoire resterait liée à l’ancien chemin.

Claude Code et Codex rangent leurs conversations par dossier de travail. Après un déplacement, une ancienne conversation peut être introuvable. Utiliser alors **Reprise courte**.

## Fichiers et confidentialité

- La recherche de mise à jour ne part que sur un clic. GitHub reçoit alors une demande ordinaire, au nom de `AtelierAI`, sans compte ni donnée de projet. Aucun compte GitHub n’est requis pour utiliser Atelier AI.
- Les réglages, historiques et copies locales résident dans `%LOCALAPPDATA%\AtelierAI` (dossiers `Data` et `Web`). Ils ne dépendent pas du dossier d’installation : l’application peut être déplacée. Une seule fenêtre Atelier AI à la fois, car deux programmes ouverts écraseraient leurs mémoires. L’application refuse donc de s’ouvrir deux fois, mais les versions antérieures à 0.3.0 ne font pas cette vérification. Retirer un projet de la liste conserve ses fichiers et ses données locales.
- Le texte de la fiche, les messages et les fichiers que le client lit peuvent être transmis au fournisseur choisi. Les clients conservent leurs propres réglages et autorisations. Éviter les secrets dans les fiches, consignes, rapports et prompts.
- L’historique des images collées et celui des messages dictés et prompts utilisés sont désactivés par défaut. Une fois activés, ils conservent jusqu’à 12 captures et 50 messages par projet. Les captures sont des PNG dans `Data\Copies`. Désactiver l’option arrête les futures copies.
- **Activité** garde jusqu’à 150 événements par session sur les 32 derniers lancements du projet. La surveillance inclut les changements d’autres logiciels et peut manquer des événements. Elle ne contient pas de différences ligne par ligne.
- Les points de restauration sont conservés dans `Data\Copies`. Les anciennes copies restent accessibles manuellement. Sont exclus les liens, caches, `.git`, `node_modules`, `DerivedDataCache`, `Binaries`, `Saved`, `Intermediate` et les autres dossiers listés dans `src\Workspace.cs`. Les exclusions personnalisées sont des noms de dossiers séparés par des virgules. Prévoir une autre sauvegarde pour les gros projets. Les copies locales peuvent contenir des données sensibles.
- Les copies faites avant et après chaque tâche sont dans `Data\Copies\…\Taches`, avec le début de la demande comme titre. Elles peuvent contenir des données sensibles du projet. Rien ne quitte le PC.
- Les chemins réseau UNC et les raccourcis vers des commandes arbitraires ne sont pas pris en charge. Ouvrir uniquement des projets de confiance.
- Chaque terminal tourne dans un petit programme séparé, `AtelierMoteur.exe`, copié dans `Data\Moteur`. Il garde en mémoire vive les 4 derniers millions d’octets affichés, jamais sur le disque, et n’accepte que le compte Windows qui l’a lancé. Une session terminée sans fenêtre reste consultable 24 heures.
- L’état de Claude Code est lu dans `.claude\sessions`, sans rien y modifier : seuls l’état et le numéro de conversation sont utilisés. Les copies de la mémoire sont dans `Data\Memoire`, le journal d’erreurs dans `Data\Journaux`.
- Un compteur d’utilisation note par jour les pages ouvertes et certains boutons, par leur nom seulement. Aucun texte, projet ou fichier, aucun envoi. Il se lit, se copie, se coupe et s’efface depuis **Réglages**.
