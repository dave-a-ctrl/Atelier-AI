# Historique des versions

De la plus récente à la plus ancienne. Chaque note décrit la version au moment de sa sortie : certaines fonctions ont changé depuis, et le [guide](docs/guide.md) décrit l’état actuel. Toutes les versions n’ont pas été publiées avec une archive : voir la page [Releases](https://github.com/dave-a-ctrl/Atelier-AI/releases).

## 0.17.0

- **Notes sur un rendu** : dans **Rendus**, **Annoter** remplace **Dessiner**. Après avoir entouré une zone, tracé une flèche ou dessiné au crayon, un champ s’ouvre pour écrire ou dicter une note. Elle s’affiche, numérotée, à côté de la zone. Un clic sur la note ou dans la zone la rouvre.
- **Envoi** : les notes sont dessinées sur la copie jointe et écrites dans la console avec leur position en pourcentage de l’image. Rien ne part sans la touche Entrée.

## 0.16.1

- **File d’attente** : une demande terminée disparaît au bout d’une heure, une demande à revoir au bout d’un jour. Une demande d’agent est retirée si son onglet reste fermé dix minutes. Une demande encore utile reste, avec sa durée d’attente.
- **Qui utilise la carte** : sous la jauge et dans **File d’attente**, le projet et le logiciel qui utilisent la carte graphique, le plus gourmand d’abord. Le projet est reconnu par le fichier ouvert dans Unreal ou Blender, ou par la conversation qui a lancé le programme. Les agents le voient aussi avec `atelier_carte`.
- **Zoom dans Décisions et Tâches** : la grande image se zoome à la molette, se déplace en glissant et charge l’original. **Dessiner dans Rendus** ouvre la même image dans la page **Rendus**.
- **Accord** : le message automatique envoyé quand la carte se libère précise qu’il ne vaut pas accord de l’utilisateur.

## 0.16.0

- **Dessiner sur un rendu** : dans **Rendus**, **Dessiner** ouvre le crayon, la flèche et le cercle, en quatre couleurs et deux épaisseurs. La molette zoome, le bouton droit déplace l’image zoomée, Ctrl + Z retire le dernier trait, Échap quitte le dessin sans l’effacer. Un dessin non envoyé est gardé jusqu’à la fermeture de l’app.
- **Envoyer dans la discussion** : une copie annotée (JPEG, 2560 pixels au plus) est jointe dans la console de la conversation choisie, avec le chemin de l’original. Rien ne part sans la touche Entrée. L’original n’est jamais modifié. Les 60 dernières copies de chaque projet restent sur ce PC, dans les données de l’app.

## 0.15.0

- **Dictée locale** : **Dictée** enregistre le micro choisi dans Windows, puis [Whisper](https://github.com/ggml-org/whisper.cpp) écrit le texte avec sa ponctuation dans la console de l’onglet. Un clic sur **Installer la dictée** télécharge environ 583 Mo depuis GitHub et Hugging Face dans `%LOCALAPPDATA%\AtelierAI\Dictee` ; chaque fichier est contrôlé par son empreinte. Ensuite, aucune connexion n’est utilisée. Le son n’est écrit sur le disque que le temps d’être transcrit, puis il est effacé. Le calcul se fait sur le processeur, pas sur la carte graphique : environ 4 secondes après une phrase, 5 à 8 si un rendu occupe déjà tout le processeur. Une longue dictée s’écrit par blocs de moins de 30 secondes, 15 minutes au plus.
- **Mots à reconnaître** : **Réglages > Dictée** garde une liste de mots de métier. Les noms des projets et de leurs agents y sont ajoutés au moment de dicter.
- **Plus de zone de texte** : les prompts, les chemins, les fichiers déposés et la dictée s’écrivent dans la console, sans être envoyés. Si le client attend une validation, le texte patiente jusqu’à la réponse pour ne pas y répondre à ta place.
- **Réponses lues** : la fin des sous-agents ne remet plus en « À lire » une réponse déjà vue. Le bouton **Lu** de la **Vue d’ensemble** marque une réponse comme lue sans ouvrir la conversation.
- **Licences de la dictée** : whisper.cpp et le modèle Whisper large-v3-turbo d’OpenAI sont sous licence MIT. Ils ne sont pas inclus dans l’archive de l’app.

## 0.14.0

- **Voix naturelle** : **Écouter** peut utiliser une voix française naturelle, au choix Estelle, Paul ou Véra. Un clic sur **Installer la voix naturelle** télécharge environ 248 Mo depuis GitHub et Hugging Face dans `%LOCALAPPDATA%\AtelierAI\Voix` ; chaque fichier est contrôlé par son empreinte. Ensuite, la lecture se fait sur ce PC et le programme de la voix n’a pas accès à Internet. Il ne tourne que le temps de préparer chaque phrase. Les voix de Windows restent disponibles. Les nombres, dates, heures et unités sont écrits en toutes lettres avant d’être lus.
- **Texte en direct** : pendant la lecture, un panneau montre la réponse, avec la phrase en cours surlignée. Un clic sur une phrase y va. Le titre donne la conversation et l’heure : seule la dernière réponse de l’onglet est lue.
- **Vue d’ensemble agrandie** : les cartes remplissent la fenêtre, quel que soit le nombre de conversations. Chacune montre **Ta demande**, puis **En train de faire**, **Ce qui a été fait** ou **Attend ta réponse**.
- **Licences de la voix** : programme [Pocket TTS](https://github.com/kyutai-labs/pocket-tts) de Kyutai, licence MIT ; modèle [pocket-tts-without-voice-cloning](https://huggingface.co/kyutai/pocket-tts-without-voice-cloning) de Kyutai, licence CC BY 4.0 ; voix Estelle en CC0, voix Paul et Véra issues du corpus VCTK, CC BY 4.0. Rien de tout cela n’est inclus dans l’archive de l’app.

## 0.13.0

- **Vue d’ensemble** : ce bouton, à gauche des onglets, affiche toutes les conversations ouvertes sur une page. Chaque carte donne l’état, la dernière demande, la fin de la console, l’avancement du projet et ses quatre derniers rendus (la dernière livraison de `Rendus_a_voir`, sinon les images les plus récentes du dossier de rendus). Un clic sur la carte ouvre la conversation, un clic sur une image l’ouvre dans **Rendus**. La colonne de droite réunit ce qui attend une décision, les réponses à lire et les dernières alertes depuis l’ouverture de l’app. Pour revenir aux onglets : le même bouton, un onglet, ou Échap.

## 0.12.0

- **Écouter** : ce bouton, en bas de la session, lit la dernière réponse de l’onglet avec une voix française de Windows. Pendant la lecture, **Pause**, **Passer** (passage suivant) et la vitesse, de 1 à 2,5×. La lecture continue si tu changes d’onglet et s’arrête si tu lances la dictée. Un chemin est dit par son dernier nom, un tableau ligne par ligne, un bloc de code est seulement annoncé. Tout se fait sur ce PC. La voix et la vitesse se règlent dans **Réglages**.

## 0.11.6

- **Dictée** remplace le bouton **Rédiger** en bas de la session : un clic ouvre la zone de message et la dictée Windows. Ctrl + Entrée met le texte dans le terminal, puis la zone se referme. Elle revient seule quand un autre bouton y place un texte, par exemple un chemin d’image.

## 0.11.5

- **Rendus à voir** : si le projet contient un dossier `Rendus_a_voir`, ses sous-dossiers nommés `AAAA-MM-JJ_HHhMM_Agent_Sujet` arrivent en tête de la page **Rendus**, le plus récent d’abord, et celui-ci s’ouvre tout seul. Ils sont lus sur le disque, sans attendre un rapport, et la liste se met à jour toutes les 15 secondes quand la page est ouverte. Les images y sont rangées par nom, donc la 01 en premier. Un dossier choisi à la main reste affiché jusqu’à la livraison suivante.

## 0.11.4

- **Pastille violette** : le client a répondu, mais un de ses sous-agents travaille encore. Le bleu qui bat est réservé au client lui-même au travail. L’alerte sonore attend toujours la fin de toute l’équipe.

## 0.11.3

- **Messages bloqués** : Claude Code ignore la touche Entrée pendant qu’il lit les images citées dans un message collé. L’app vérifie maintenant que Claude a pris chaque message qu’elle écrit, et appuie de nouveau sur Entrée si besoin, trois fois au plus. Elle s’arrête si tu écris dans l’onglet. Après 12 secondes sans effet, elle te prévient ; un échange revient alors dans **Décisions**. Codex ne dit pas s’il a pris un message : rien ne change pour lui.
- **Chemins d’images** : dans un échange, ils sont transmis comme du texte et ne sont plus remplacés par les images.

## 0.11.2

- **Exceptions** : dans **Mémoire partagée**, un réglage commun peut avoir une autre valeur pour un projet. L’agent de ce projet reçoit la sienne, les autres gardent la valeur commune. Quand les rapports donnent une autre valeur propre à un projet, la page le signale et propose d’en faire une exception.
- **Contradictions** : un agent relié reçoit la consigne de te demander avant d’appliquer un réglage commun contraire à une décision écrite de son projet. C’est une consigne, pas un blocage.
- **Projets non reliés** : la page liste ceux dont les agents ne reçoivent pas les réglages retenus, avec un accès direct à **Connexions**.

## 0.11.1

- **Mémoire partagée** : nouveau nom du bouton **Recherche**. La page réunit les réglages retenus, les choix proposés et la recherche dans les rapports. L’onglet **Mémoire** d’un projet ne concerne que ce projet.
- **Tri en arrière-plan** : **Proposer des choix** lance Claude ou Codex sans onglet ni conversation, sans outil et sans accès aux fichiers. Il ne reçoit que les passages trouvés. Un bouton **Arrêter** l’interrompt. Fermer l’application aussi.
- **Décisions** : une image créée par une tâche n’y arrive plus d’office. Elle reste dans **Rendus**, où elle peut être acceptée ou refusée. Un agent relié dans **Connexions** demande un avis avec l’outil `atelier_choix` ; les autres posent leur question dans leur réponse. Une mission dont l’onglet a été fermé reste dans **Missions**, sans alerte.

## 0.11.0

- **Réglages triés par une IA** : dans **Mémoire partagée**, cherche un sujet, puis **Proposer des choix**. Claude ou Codex lit les passages trouvés et propose pour chaque réglage une à quatre valeurs, valables partout ou propres à un projet, avec une valeur conseillée. Le nombre de passages et une estimation des tokens sont affichés avant. Les choix arrivent dans **Décisions**.
- **Ta décision** : rien n’est retenu sans ton clic. **Retenir les conseils sûrs** ne prend que les valeurs communes que rien ne contredit et dont la citation a été retrouvée. Tu peux retenir une valeur, écrire la tienne, la limiter à un projet, l’écarter ou revenir dessus. Un nouveau tri remplace les propositions en attente, jamais les réglages retenus.
- **Sources** : chaque valeur cite un rapport. L’app cherche la citation dans ce fichier et signale celle qu’elle ne retrouve pas. Une citation retrouvée prouve que la phrase existe, pas que le réglage est bon.
- **Usage par les agents** : l’outil `atelier_memoire` rend d’abord les réglages retenus, pour les projets reliés dans **Connexions**. Ailleurs, **Copier** ou **Mettre dans le message**.
- **Dossiers en plus** : **Mémoire partagée → Dossiers cherchés en plus** ajoute un dossier hors des projets, par exemple celui de tes agents. Seuls ses fichiers `.md` sont lus, sur six niveaux, sans les archives ni les sauvegardes.
- **Limites du tri** : environ 110 000 caractères par tri, les passages les plus récents d’abord, et 15 choix au plus. Un seul tri à la fois, arrêté après 15 minutes.
- **Aperçu au survol** : la souris posée sur le chemin d’une image dans le terminal affiche cette image (JPEG, PNG, BMP ou GIF), même si le chemin contient des espaces ou passe à la ligne. Rien ne s’affiche si le fichier n’existe pas.
- **Pastille** : elle bat de nouveau pour un client au travail, par paliers, sans occuper le processeur.

## 0.10.1

- **Zoom dans les rendus** : la molette zoome là où pointe la souris, un glisser déplace l’image, un double-clic passe à 100 % (un pixel de l’image pour un pixel de l’écran) puis revient à l’image entière. Touches **+**, **-** et **0**. **Agrandir** masque le reste de la page. L’original est lu dès le premier zoom, jusqu’à 8 192 pixels de côté. Il est affiché en JPEG de haute qualité : pour juger un détail au pixel près, ouvre le fichier. En comparaison, les deux images zooment ensemble, et le zoom reste en place d’une variante à l’autre.
- **Variantes** : toutes les variantes d’une vue sont affichées.
- **Échanges entre projets** : une question restée sans réponse arrive dans **Décisions** et peut être posée de nouveau. Une étape de mission qui attend un autre projet n’est plus signalée comme arrêtée, et un projet occupé par une mission n’est plus annoncé comme fermé.
- **Affichage** : la pastille d’un client qui travaille ne clignote plus, ce qui occupait le processeur sans arrêt. Un avertissement masqué ne cache plus le suivant.

## 0.10.0

- **Nouvelle présentation** : la colonne de gauche montre les décisions à prendre, puis les projets récents avec leur état. Le projet affiché est toujours celui de l’onglet. Ses pages (Session, Rendus, Tâches, Mémoire, Tableau de bord, Plus) s’ouvrent à la place du terminal ; Échap y revient. **Ctrl + Tab** et **Ctrl + Maj + Tab** passent d’un onglet à l’autre. Dans **Réglages**, un bouton remet l’ancienne présentation, avec les mêmes sessions et la même mémoire.
- **Couleurs** : orange, une réponse est attendue ; bleu, un client travaille ; violet, il a répondu et un de ses agents travaille encore ; vert plein, une réponse est à lire ; cercle vert, session ouverte ; cercle gris, aucune session.
- **Rendus** : une grande image, ses variantes et les autres vues du dossier. Les fichiers de même nom sont regroupés, sans leur numéro `v01`, et une suite d’au moins huit images numérotées compte comme un film. Les flèches changent d’image, un curseur compare deux variantes, et un rendu à juger s’accepte ou se refuse sur place. Les 1 500 images les plus récentes sont lues.
- **Échanges entre projets** : une conversation peut demander une information à un autre projet, par exemple les chemins de ses dernières images. Elle le fait par l’outil `atelier_projets`, si son projet est relié dans **Connexions**, ou par toi depuis la page **Échanges**. La question est envoyée à la dernière conversation ouverte du projet interrogé dès qu’elle est au repos, puis sa réponse revient avec la liste des fichiers réellement présents. Si aucune conversation n’est ouverte, un bouton propose de l’ouvrir.
- **Limites des échanges** : chaque question et chaque réponse consomment des tokens des deux côtés. L’agent interrogé reçoit la consigne de répondre en lecture seule ; c’est une consigne, ses permissions habituelles restent la vraie barrière. Il ne peut pas poser lui-même une question pendant qu’il répond. Une seule question à la fois vers un même projet, 12 par heure et par projet. Une réponse sans sa marque attend ta relecture. Les agents peuvent aussi être soumis à ton accord, ou coupés. La fenêtre doit rester ouverte.
- **Notes** : le bouton **Notes** ouvre les notes privées du projet à côté du terminal. Elles ne sont jamais transmises aux agents.
- **Nouveautés** : après une mise à jour, une fenêtre présente une fois ce qui change. Elle se relit dans **À propos**.
- **Compteur d’utilisation** : il note par jour les pages ouvertes et certains boutons, par leur nom seulement. Aucun texte, projet ou fichier, aucun envoi. Il se lit, se copie, se coupe et s’efface depuis **Réglages**.

## 0.9.1

- **Utilisation réelle** : la première ligne sous les boutons donne le pourcentage mesuré, en moyenne sur 15 secondes : au repos sous 10 %, utilisée, très utilisée à partir de 50 %. Elle ne dit plus « libre » ni « tu utilises la carte ».
- **État de la file** : la seconde ligne dit si une demande peut partir ou ce qui la retient. Les deux peuvent différer : la vue d’un Unreal laissé ouvert occupe la carte sans retenir la file.
- **Unreal ouvert par un script** : il retient la file tant que son journal avance, puis 5 minutes après la dernière ligne utile. Un Unreal que tu as ouvert retient aussi la file quand un agent s’en sert par le serveur MCP d’Unreal. L’agent du même projet garde le droit de demander la carte.
- **Limites** : un calcul muet pendant plus de 5 minutes, sans fenêtre de rendu, n’est plus reconnu. Si le journal d’un Unreal ouvert par un script est illisible, la file attend tant que la carte dépasse 30 %. Un agent qui pilote ton Unreal par un autre moyen que MCP n’est pas vu.

## 0.9.0

- **Missions** : un objectif, puis des agents qui travaillent l’un après l’autre. Chaque étape ouvre son propre onglet, en arrière-plan, et reçoit l’objectif, sa fiche d’agent, ta consigne et le rapport de l’étape précédente. Les agents proposés sont ceux du projet et du profil Windows, au format Claude ou Codex. Une **étape libre** n’a pas de fiche, seulement ta consigne.
- **Validation** : par défaut, la chaîne s’arrête après chaque étape. **Décisions** montre le bilan et la suite proposée : accepter, demander une correction au même agent ou faire relire. Décocher **Je valide avant la suite** pour enchaîner.
- **Relecture croisée** : Claude relit le travail de Codex, ou l’inverse, seulement à la demande. La consigne est en lecture seule. Les relectures vont dans le sous-dossier `Relectures` des rapports. Le bouton existe aussi dans le détail d’une tâche.
- **Passage de relais** : si un client s’arrête, atteint sa limite d’utilisation ou si son onglet est fermé, **Continuer avec** l’autre client reprend l’étape, avec les mêmes rapports et l’état réel des fichiers.
- **Plafond** : chaque mission a une limite en tokens neufs, sans la relecture du cache, sous-agents compris. Le client ne donne son compte qu’à la fin de chaque réponse : un dépassement est normal. Au plafond, la mission se met en pause et le client est interrompu. Une commande en cours n’est jamais coupée.
- **Carte graphique** : une étape peut attendre que la carte soit libre, et garde sa place dans la file pendant son travail.
- **Mémoire partagée** (d’abord nommée **Recherche**) : retrouve un réglage ou une décision dans les rapports de tous les projets, avec la date et la source. La recherche porte sur les mots, sans modèle, sur ce PC. Les agents reliés ont le même outil, `atelier_memoire`.
- Une mission demande les mêmes permissions qu’une session ordinaire. Elle ne publie rien. Une seule mission à la fois par projet, 12 étapes au plus.

## 0.8.1

- **Unreal laissé ouvert** : sa vue temps réel occupe la carte même en arrière-plan, et la file ne partait jamais. Après 10 minutes sans utiliser Unreal (réglable), cette charge ne compte plus. Un rendu Movie Render Queue, un autre programme qui dépasse 30 % ou une mémoire presque pleine retiennent toujours la file. Un calcul long que tu lances toi-même dans Unreal, sans fenêtre de rendu, n’est pas reconnu : pour une demande qui ne doit pas le croiser, coche « Attendre aussi que les logiciels 3D soient fermés ».

## 0.8.0

- **État de la carte graphique** : sous « File d’attente », une ligne indique l’utilisation réelle de la carte, et une autre si une demande de la file peut partir, avec la raison. La lecture est locale et n’arrête ni ne ralentit aucun programme.
- **File d’attente** : écris une demande lourde maintenant, choisis l’onglet Claude ou Codex, et Atelier AI l’envoie quand la carte est libre depuis deux minutes. Une seule tâche part à la fois. Tu peux fixer une heure de départ, attendre la fermeture des logiciels 3D, lancer sans attendre ou retirer la demande. Dans « Rédiger », « Quand la carte est libre » y envoie le texte en cours.
- **Ce qui retient une demande** : tu as utilisé Unreal, Blender ou un autre logiciel 3D dans les 10 dernières minutes (réglable), un rendu tourne en arrière-plan, la carte dépasse 30 % ou sa mémoire est presque pleine, l’onglet travaille, attend une validation ou contient un texte commencé. La raison est toujours affichée.
- **Agents des projets reliés** : l’outil `atelier_carte` leur demande de réserver la carte avant un rendu ou un calcul lourd. Si elle est prise, ils terminent leur tour et Atelier AI les relance à leur tour. C’est une consigne : une commande lancée sans la demander n’est pas bloquée.
- **Limites** : la fenêtre doit rester ouverte, même réduite. La charge n’est lue que sur une carte NVIDIA ; sans elle, seuls les logiciels ouverts comptent. Une tâche déjà partie n’est pas interrompue si tu reviens dans Unreal. Une option empêche la mise en veille du PC tant que la file n’est pas vide.
- **Autorisations** : les boutons « Autoriser » sont toujours proposés, même quand le conseil est de refuser.

## 0.7.1

- **Demandes expliquées** : chaque demande d’autorisation indique qui demande, pour quel projet, ce que tu avais écrit, ce que disait le client, puis ce que change chaque réponse. Un conseil signale une demande devenue inutile, et un bouton ouvre la conversation d’origine.
- **Demandes inutiles évitées** : si Search Console ou Apps Script n’est pas configuré pour le projet, aucune autorisation n’est demandée. Le client l’indique dans sa réponse.

## 0.7.0

- **Page Décisions** : les demandes de validation des clients, les opérations bloquées et les rendus à juger sont réunis au même endroit, tous projets confondus. Aucune fenêtre ne s’ouvre : le bouton « Décisions » affiche leur nombre.
- **Validations** : la question du client est affichée telle quelle. « Accepter une fois » et « Refuser » n’apparaissent que pour une question simple, et la réponse ne part que si la question n’a pas changé. Sinon, ouvre l’onglet.
- **Rendus avant et après** : chaque image créée ou remplacée par une tâche est présentée avec la version précédente, ou avec l’image la plus proche du même dossier. Un clic les superpose avec un curseur. Tu peux accepter, refuser ou commenter : le refus et le commentaire sont envoyés au client s’il est libre, sinon le message l’attend dans « Rédiger ». Les formats PNG, JPEG, BMP et GIF sont reconnus.
- **Retour arrière par tâche** : la page « Tâches » liste ce que chaque demande a créé, modifié ou supprimé. « Tout annuler » remet les fichiers dans leur état d’avant, ou aucun si l’un d’eux est utilisé par un logiciel. Ce qui est remplacé ou retiré est d’abord copié, et l’annulation se reprend pendant 14 jours.
- **Précautions** : un fichier modifié depuis la tâche, ou peut-être antérieur à elle, n’est jamais touché sans être coché. Ferme Unreal et Blender avant d’annuler : un logiciel qui a gardé un fichier en mémoire peut l’enregistrer de nouveau.
- **Limites** : la liste montre tout ce qui a changé dans le dossier pendant la tâche, y compris par un autre logiciel. Sans la « Protection complète » du projet, les fichiers de plus de 200 Mo et ce qui dépasse 3 Go n’ont pas de copie d’avant et ne peuvent pas être remis. Les dossiers ignorés (Git, caches, Binaries, Saved…) et les rapports ne sont pas suivis. Une annulation ne concerne que les fichiers, pas ce qui a été publié en ligne.
- **Espace disque** : 30 tâches ou 14 jours au plus par projet, environ 6 Go sans la protection complète, sur le disque du profil Windows. Les copies s’arrêtent s’il reste moins de 10 Go libres.

## 0.6.0

- **Sessions qui continuent sans la fenêtre** : à la fermeture, **Fermer la fenêtre, laisser travailler** garde Claude et Codex au travail. À la réouverture, chaque onglet revient avec son nom, sa place, son écran et les réponses arrivées entre-temps. Une demande de validation attend le retour. Il en va de même pendant une mise à jour ou après une panne de l’affichage. Éteindre le PC ou fermer la session Windows arrête les clients. **Tout arrêter** les ferme comme avant.
- **États donnés par les clients** : Claude Code et Codex indiquent eux-mêmes s’ils travaillent, attendent une réponse ou ont fini. **Validation requise** disparaît dès la réponse, même sans la touche Entrée. Si un client ne donne pas son état, Atelier AI revient aux journaux et au texte affiché.
- **Copies de la mémoire** : **Réglages → Copies de la mémoire**. La mémoire des projets, les notes, les raccourcis et les réglages sont copiés pendant le travail et à la fermeture, avec une copie par jour sur 14 jours. Si la mémoire est abîmée au démarrage, la dernière copie est reprise et signalée en bas de la fenêtre.
- **Journal d’erreurs** : **Réglages → Journal d’erreurs** liste les erreurs d’Atelier AI sur ce PC, sans texte de conversation ni envoi.

## 0.5.1

- **Plus de fenêtres d’alerte** : les cartes de résultat sont retirées. L’onglet garde sa couleur et son badge. Une copie terminée, une panne de site ou une demande d’intervention s’affiche sur une ligne en bas de la fenêtre. Seule une erreur apparaît encore quelques secondes au-dessus du terminal.
- **Menu des projets** : clic droit sur un projet de la liste. Un projet dont des onglets sont ouverts ne peut pas être retiré.
- **Chemins sur deux lignes** : Ctrl + clic fonctionne aussi quand la phrase continue après le chemin, et ouvre le fichier plutôt que son dossier parent.
- **Suivi** : le nombre d’opérations à traiter s’affiche de nouveau, et les pages Suivi et Opérations se remettent à jour seules.

## 0.5.0

- **Son d’Atelier AI** : un son quand une tâche est terminée, un autre quand une validation est attendue. Les notifications Windows ne sont plus utilisées. Volume, écoute et coupure dans **Réglages**.
- **Fin de toute l’équipe** : quand le client délègue à des sous-agents, l’onglet affiche « Sous-agents en cours ». Le son arrive une seule fois, après la réponse finale. Un sous-agent sans activité pendant 30 minutes n’est plus attendu.
- **Nouveaux messages** : un badge rouge sur l’onglet compte les réponses pas encore vues, une par réponse finale. Les commentaires écrits pendant le travail ne comptent pas. Il disparaît quand l’onglet est à l’écran, et la pastille bleue « Terminé » devient verte « Disponible ».
- **Liens web** : Ctrl + clic ouvre les adresses `https://`, `http://` et `www.` dans le navigateur par défaut.
- **Chemins sur plusieurs lignes** : Ctrl + clic fonctionne aussi dans un cadre, dans un tableau et jusqu’à quatre lignes.
- **Lire un rapport** : bouton **Lire** à côté de chaque fichier dans **Reprise avec rapports**, sans démarrer de client.
- **Mise à jour** : **Réglages → À propos → Rechercher une mise à jour** compare la version installée à la dernière publiée sur GitHub, et à celle compilée dans le dossier voisin `Source\bin` s’il existe. **Installer et redémarrer** vérifie l’archive avec l’empreinte SHA-256 donnée par GitHub, ferme les onglets comme en quittant, archive la version actuelle dans `Anciennes-versions`, à côté du dossier de l’application, puis rouvre Atelier AI. Le bouton **Reprendre les onglets** retrouve alors ceux qui étaient ouverts. Atelier AI doit être seul dans son dossier. Une version antérieure à la 0.5.0 se remplace encore à la main.
- **Ordre des onglets** : les glisser dans la barre. L’ordre est conservé pour la réouverture.

## 0.4.0

Rien ne change pour un projet tant que **Connexions → Relier ce projet** n’est pas activé. Un projet relié donne à ses nouvelles sessions Claude Code et Codex des outils communs, le journal des opérations, les droits accordés et les profils d’agents du projet. Les réglages des deux clients ne sont pas modifiés.

| Rubrique | Utilité |
| --- | --- |
| **Connexions** | Une ligne par service : identité, lecture vérifiée, écriture autorisée, écriture testée, dernier contrôle et dernier échec. **Tester** lit seulement. **Test réel** demande au client d’ouvrir une page dans Chrome et consomme des tokens. |
| **Autorisations** | Droits par client, service, cible et action (lecture, modification, publication, envoi), avec durée et révocation immédiate. |
| **Opérations** | Journal préparé, simulé, publié, vérifié, bloqué, avec date, agent, cible et preuve. Une opération simulée ne peut pas devenir « vérifiée ». Autoriser prépare le message de reprise dans le bon onglet. |
| **Publication** | Copies des fichiers en ligne avant remplacement, captures FR et EN dans un navigateur isolé, mesures Search Console. |
| **Surveillance** | Contrôle d’adresses HTTPS avec fréquence, plage horaire, fuseau et pause. Une alerte par panne, puis le rétablissement. |
| **Suivi** | Tous les projets, leurs agents, blocages, dernières vérifications et rapports. |

La mise en route et les limites sont dans le [guide](docs/guide.md#connexions-et-services).

## 0.3.0

1. **Activité et notifications** suivent les événements enregistrés par le client. Le silence du terminal ne suffit plus à déclarer une tâche terminée. Les demandes d’autorisation peuvent encore être détectées à partir du texte affiché. Vérifier le terminal en cas de doute.
2. **Tableau de bord** réunit avancement, prochaine étape, sessions, rapports, rendus et consommation du projet.
3. **Sauvegardes** crée des points locaux sans les anciens plafonds de taille ou de nombre de fichiers. Les fichiers identiques partagent une copie vérifiée par SHA-256.
4. **Restaurer** remet les fichiers du point choisi à leur emplacement après confirmation et sauvegarde de sécurité. Les fichiers ajoutés depuis restent en place. Fermer les logiciels qui modifient le projet. Prévoir de la place pour les copies et les fichiers temporaires.
5. **Historique** permet de parcourir et de rechercher les messages utilisateur et assistant disponibles dans les journaux locaux Claude Code et Codex, au-delà du défilement du terminal. Les appels d’outils bruts et raisonnements internes sont exclus. La recherche est locale. Les échanges supprimés, non journalisés ou de format incompatible sont indisponibles.
6. **Conflits** signale les autres onglets et les processus Claude, Codex ou Atelier AI détectés par Windows sur le même dossier. Un processus sans accès ouvert sur ce dossier précis peut échapper au contrôle.
7. **Rapport à la fermeture** propose de demander un rapport avant de quitter. Dans **Réglages**, activer la demande automatique pour les sessions disponibles. Cette option est désactivée par défaut car elle peut consommer des tokens. Laisser la saisie du client vide, accepter les autorisations et attendre l’enregistrement du rapport et la fin de réponse. Si le signal manque, vérifier le rapport avant de fermer manuellement.
8. **Consommation** affiche les compteurs d’entrée, de sortie et de cache communiqués par le client. Ils ne constituent pas une facture. Si plusieurs journaux peuvent correspondre à un onglet, le suivi peut rester indisponible.

**Réglages → À propos** indique la version, la licence, les composants, le dossier des données et le lien GitHub. Les notifications, historiques des captures et brouillons insérés et la proposition de retrouver les onglets précédents se règlent aussi dans **Réglages**.

## 0.2.0

- Reprise à trois niveaux automatisée pour Claude Code et Codex.
- Détection vérifiée des rendus et des raccourcis.

## 0.1.0

- Première version : mémoire par projet, terminaux Claude Code et Codex, rapports et outils de travail. Licence MIT.
