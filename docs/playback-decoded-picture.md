---
description: Explains, in French, the second brick of Deckle's playback core — decoding one key frame into a picture (crate deckle-playback-ffmpeg, through the ffmpeg program), the formats and Rust notions the code uses, how it was checked, the choices, the licence question, what a decoder of our own will replace, and a reading order for the code.
---

# La deuxième brique du cœur de lecture : décoder une image

Cette note accompagne le code de `native/deckle-playback-ffmpeg`, et le type `Picture` de `native/deckle-playback`. Elle est la suite de `docs/playback-key-frame.md`, qui explique la première brique : les mots qui y sont définis (conteneur, codec, image clé, unité NAL, enregistrement de configuration, `hvcC`, `avcC`, profondeur de bits, crate, `Result`, `enum`, `struct`, `Vec<u8>`, `unsafe`) ne sont pas redéfinis ici. Elle est écrite pour être lue à côté du code, pendant une séance d'une heure. Les chemins sont relatifs à `native/`, sauf mention contraire.

Trois marques de confiance reviennent dans le texte.

- Établi : lu dans une source (les normes ITU-T, le code de FFmpeg, les pages de la GNU et de FFmpeg) ou vérifié en lançant le code sur de vrais fichiers.
- Choix : une décision prise pour cette brique. Un autre choix aurait marché aussi.
- Interprétation : tiré de connaissances générales, non vérifié pour cette note. Une seule section en porte la marque.

## Ce que fait cette brique

À partir d'une `KeyFrame` (la forme commune de la première brique), la brique donne une `Picture` : une largeur, une hauteur, un format de pixel (le chroma et la profondeur de bits) et les échantillons. Le décodage passe par FFmpeg.

Elle décode une seule image. Il n'y a ni boucle de lecture, ni son, ni saut à un instant, ni changement de taille, ni conversion de couleur.

## Les mots

- Un décodeur est le programme qui transforme une image compressée en pixels.
- Un pixel est un point de l'image.
- Un échantillon (sample) est un nombre qui décrit un pixel : sa luminosité, ou une part de sa couleur.
- Un plan (plane) est la grille de tous les échantillons d'une même sorte, rangés ligne par ligne.
- La luminosité s'appelle la luminance (Y). La couleur est portée par deux plans de chrominance, Cb et Cr. L'ensemble s'appelle YUV. Une image monochrome n'a que le plan Y.
- 4:2:0, 4:2:2 et 4:4:4 disent combien d'échantillons de couleur il y a pour la luminosité. En 4:2:0, les plans de couleur ont la moitié de la largeur et la moitié de la hauteur. En 4:2:2, la moitié de la largeur et toute la hauteur. En 4:4:4, la taille entière. Quand la taille est impaire, on arrondit vers le haut.
- Le recadrage (conformance window, cropping) : l'image codée peut être plus grande que l'image montrée. Un film de 1080 lignes est souvent codé sur 1088. Le recadrage dit ce qu'il faut couper. La `Picture` est l'image déjà recadrée.
- Un flux brut Annex B est un flux H.264 ou H.265 sans conteneur. L'Annexe B des deux normes le décrit. Chaque unité NAL y est précédée d'un code de départ (start code), les quatre octets `00 00 00 01`.
- Un processus est un programme en train de tourner. Ici, notre code lance `ffmpeg` comme un second processus.
- Un tube (pipe) est un tuyau entre deux processus. L'entrée standard est le tube par lequel un programme reçoit des octets ; la sortie standard est celui par lequel il en rend.
- YUV4MPEG (fichier `.y4m`) est le fichier le plus simple pour des images décodées : une ligne de texte qui donne la taille et le format, puis, pour chaque image, une ligne `FRAME` et les échantillons.
- PNG est un format d'image en couleurs RGB que tout visionneur ouvre.
- Un thread est un fil d'exécution : deux threads font deux choses en même temps dans le même programme.
- La licence GPL est la licence de Deckle (GPL-3.0-or-later). Voir la section sur la licence.

### Rust

- `pub fn` déclare une fonction visible hors de son fichier. `decode` en est une.
- `impl PixelFormat { … }` range des fonctions qui appartiennent à un type. `samples_len` en est une.
- `match` choisit une branche selon la valeur. Avec un tuple, on regarde deux valeurs à la fois : `match (chroma, bit_depth)` dans `y4m::write` choisit un nom pour chaque couple, par exemple `(Chroma::Yuv420, 8)`.
- `Command` (dans `std::process`) décrit un programme à lancer, avec ses arguments et ses tubes.
- `thread::scope` lance des threads qui doivent avoir fini avant la sortie du bloc. Ils peuvent donc emprunter des données du fil principal.
- `#[test]` marque une fonction que `cargo test` exécute. `assert_eq!(a, b)` échoue si `a` n'est pas égal à `b`. Les types de la brique dérivent `PartialEq`, ce qui permet ce `==` sur deux `Picture`.

## La frontière : une signature

La frontière du décodage est une signature : `fn(&KeyFrame) -> Result<Picture>`. Elle prend une `KeyFrame` prêtée, elle rend une `Picture` ou une erreur.

Les deux types sont dans le cœur pur, `deckle-playback`, qui n'a aucune dépendance et aucun `unsafe`. FFmpeg est dans un autre crate, `deckle-playback-ffmpeg`, qui dépend du cœur. Le cœur ne le connaît pas.

Un décodeur écrit en Rust plus tard fournira une fonction de même signature. Le test de comparaison sera alors :

`assert_eq!(notre_decode(&kf)?, deckle_playback_ffmpeg::decode(&kf)?)`

Choix : pas de `trait` pour l'instant. Il n'y a qu'un décodeur. Une signature suffit tant qu'il n'y en a pas un second.

## La disposition de `Picture.samples`

Les échantillons sont rangés plan après plan : le plan Y, puis Cb, puis Cr (absent en monochrome). Chaque plan est écrit ligne par ligne, de haut en bas, sans remplissage entre les lignes. Un échantillon prend un octet à 8 bits, deux octets en petit-boutiste (little-endian, l'octet de poids faible d'abord) au-dessus de 8 bits.

`PixelFormat::samples_len` calcule la longueur : `largeur × hauteur` pour Y, deux plans de couleur de la taille donnée par le chroma, le tout multiplié par un ou deux octets. Les types sont dans `deckle-playback/src/picture.rs`.

Établi : c'est exactement la disposition de YUV4MPEG et de la sortie brute de ffmpeg. Aucune réorganisation n'est donc nécessaire entre ffmpeg et la `Picture`.

## Pourquoi la comparaison peut être exacte

Établi, lu dans les PDF officiels de l'ITU-T.

- H.265 (édition 01/2026), clause 8.1.1 : « all decoders that conform to a specified profile, tier and level will produce numerically identical cropped decoded output pictures ».
- H.264 (édition 06/2026), clause 8 : « all decoders shall produce numerically identical results ».

Deux décodeurs corrects donnent donc la même image, octet pour octet, après recadrage. C'est pourquoi la norme définit l'image recadrée, et pourquoi la `Picture` l'est aussi.

Ce qui sort de cette exactitude : le post-traitement des messages SEI, comme la synthèse de grain de film, et toute conversion en couleurs RGB pour l'écran. La `Picture` s'arrête avant l'un et l'autre.

## Comment on joint FFmpeg

Choix, avec sa raison. FFmpeg 9.0.2 est déjà installé sur la machine par Scoop (version « full » de gyan.dev, statique, configurée avec `--enable-gpl --enable-version3`). On y trouve les programmes `ffmpeg`, `ffprobe` et `ffplay`, mais pas les bibliothèques de développement : ni en-têtes, ni `.lib`.

Deux chemins existaient.

- Lier les bibliothèques de FFmpeg : il faut installer les bibliothèques de développement, écrire un script de construction, appeler du C avec `unsafe`. Plusieurs centaines de lignes.
- Lancer le programme `ffmpeg` comme un processus à part.

Choisi : le processus. Rien à installer, pas d'`unsafe`, pas de C dans la construction, le moins de code.

Le coût : un processus lancé par image, quelques dizaines de millisecondes. Cela ne gêne pas pour une référence de test et pour voir une image. Cela ne convient pas pour jouer un film à 24 images par seconde. Ce n'est pas le travail de cette brique, et le décodeur à nous remplacera celui-ci.

## Comment `decode` marche

Le code est dans `deckle-playback-ffmpeg/src/lib.rs`. Trois étapes.

### 1. De la `KeyFrame` au flux brut (`src/annex_b.rs`)

Dans un conteneur, chaque unité NAL est précédée de sa longueur, et les jeux de paramètres sont rangés une fois dans l'enregistrement de configuration. Dans un flux brut Annex B, chaque unité NAL est précédée d'un code de départ `00 00 00 01`, et les jeux de paramètres viennent en premier. Les unités NAL elles-mêmes sont les mêmes octets.

`annex_b::annex_b` écrit donc d'abord les jeux de paramètres tirés de l'enregistrement, chacun derrière un code de départ, puis chaque unité NAL de l'image, derrière le sien.

Établi : la disposition de `hvcC` et de `avcC` est lue dans le code de FFmpeg (`hvcc_write` dans `libavformat/hevc.c`, `ff_isom_write_avcc` dans `avc.c`), comme pour la première brique.

- `hvcC` : on saute 21 octets fixes, la longueur du champ de taille est dans les 2 bits de poids faible de l'octet 21, puis viennent les tableaux d'unités.
- `avcC` : on saute 4 octets, la longueur du champ de taille est dans l'octet 4, le nombre de SPS dans les 5 bits de poids faible de l'octet 5, puis les SPS, puis le nombre de PPS et les PPS.

Une unité plus longue que ce qui reste est refusée avec `Error::Decode`, jamais lue hors des bornes. La fonction `take` fait cette vérification à chaque lecture.

### 2. Le processus (`run_ffmpeg`)

`run_ffmpeg` lance :

`ffmpeg -hide_banner -loglevel error -nostdin -f hevc|h264 -i pipe:0 -frames:v 1 -f yuv4mpegpipe -strict -1 pipe:1`

Le flux brut entre par l'entrée standard, l'image sort par la sortie standard. `-frames:v 1` arrête après une image. `-strict -1` laisse YUV4MPEG porter des échantillons au-dessus de 8 bits.

L'entrée est écrite par un second thread, pendant que le fil principal lit la sortie. Un tube a un tampon petit : si on écrivait tout avant de lire, ffmpeg bloquerait sur sa sortie pleine pendant que nous bloquerions sur son entrée pleine. Un troisième thread lit les messages d'erreur de ffmpeg pour la même raison.

Si ffmpeg échoue, ou ne rend rien, ses messages d'erreur deviennent la raison de `Error::Decode`.

### 3. La lecture du YUV4MPEG (`src/y4m.rs`)

`y4m::read` lit une ligne de texte, par exemple `YUV4MPEG2 W64 H64 F25:1 Ip A1:1 C420p10 XYSCSS=420P10`. Seuls `W`, `H` et `C` comptent : largeur, hauteur, chroma et profondeur. Puis vient une ligne `FRAME`, puis les échantillons. Si les échantillons sont plus courts que `samples_len`, l'image est refusée.

Choix : YUV4MPEG plutôt que de la vidéo brute, parce que son en-tête dit lui-même la taille et le format de pixel. On n'a donc jamais à dire à ffmpeg quel format produire, et il ne convertit rien.

Établi en lançant ffmpeg 9.0.2 : les valeurs de `C` qu'il écrit sont `420jpeg` (4:2:0 en 8 bits), `420p10`, `422`, `422p10`, `444`, `444p12`, `mono`, `mono10`, `mono16`.

Limite connue : si ffmpeg décodait un jour vers un format que YUV4MPEG ne peut pas porter (du 4:4:4 codé en RGB, par exemple), il convertirait sans rien dire. Cela n'est arrivé sur aucun fichier d'ici.

`y4m::write` fait le chemin inverse. Il sert au programme `picture` et aux tests.

## La nouvelle erreur

`Error::Decode { reason: String }` est dans `deckle-playback/src/error.rs`. Son message est « the picture could not be decoded: … ». La `reason` est le mot du décodeur. C'est un `String` et non un texte fixe, parce qu'elle contient ce que ffmpeg a dit.

La porte C (`deckle-playback-ffi`) la nomme `decode`. L'application Windows n'utilise pas le décodage : son repli le couvre.

## Voir une image : le programme `picture`

Depuis la racine du dépôt :

`cargo run --release --manifest-path native/deckle-playback-ffmpeg/Cargo.toml --bin picture -- <fichier .mkv ou .heic> <sortie .png ou .y4m>`

Il décode la première image clé d'un film, ou l'image d'une photo, et l'écrit.

- `.y4m` garde les échantillons décodés exactement. Le fichier s'ouvre dans ffplay ou mpv.
- `.png` demande à ffmpeg de convertir en couleurs RGB qu'un visionneur ouvre. La conversion est celle de ffmpeg, hors de la brique : elle n'est là que pour les yeux.

Pour une photo découpée en grille, le programme décode la première tuile seulement : assembler les tuiles n'est pas le travail de cette brique. La rotation d'une photo (`irot`) n'est pas appliquée. La première image clé d'un film est souvent noire, car les films s'ouvrent sur du noir ; une photo montre davantage.

## La licence

Établi en partie. Le dépôt est sous GPL-3.0-or-later.

La FAQ de la GNU GPL dit que les tubes, les sockets et les arguments de ligne de commande sont « communication mechanisms normally used between two separate programs ». Lancer ffmpeg comme un processus à part, c'est donc normalement deux programmes côte à côte, et non une œuvre combinée. La FAQ ajoute que c'est, en dernier ressort, une question pour les juges.

La page légale de FFmpeg dit que FFmpeg est sous LGPL 2.1 ou plus, et devient GPL quand il est construit avec des parties GPL (`--enable-gpl`). C'est le cas de la version de Scoop (GPLv3, à cause de `--enable-version3`).

Tant que Deckle ne livre pas `ffmpeg.exe` (l'utilisateur l'installe), la licence de FFmpeg ne demande rien à Deckle.

Si Deckle livrait un jour `ffmpeg.exe`, il devrait l'accompagner du texte de sa licence et d'une offre du code source de cette version exacte. Incertain : ce dernier point n'a pas été vérifié mot à mot contre gnu.org.

## Comment c'est vérifié

Les tests unitaires, dans les fichiers de code.

- `PixelFormat::samples_len` : 2 tests, dans le cœur (taille impaire arrondie vers le haut, deux octets à 10 bits).
- `annex_b` : 2 tests (les jeux de paramètres puis chaque unité derrière un code de départ ; une unité trop longue est refusée).
- `y4m` : 3 tests (écrire puis lire à six formats ; l'en-tête 10 bits que ffmpeg écrit ; une image trop courte est refusée).

Les tests de bout en bout, `tests/decode.rs` : 4 tests. Chacun décode de deux façons et exige la même image, octet pour octet : notre lecture du fichier suivie de `decode`, contre ffmpeg qui lit lui-même tout le fichier (`ffmpeg -i fichier`).

- Sur les fixtures du cœur : `hevc-10bit.mkv` (64×64, 4:2:0, 10 bits) et `avc.mkv` (64×64, 4:2:0, 8 bits).
- Pour le HEIC : aucun outil de la machine n'écrit de HEIC, et aucun HEIC dont la licence permette une copie n'a été trouvé. Le test enveloppe donc l'image clé du film HEVC dans le plus petit HEIC que HEIF permette (`ftyp`, `meta` avec `hdlr`, `pitm`, `iinf`, `iloc`, `iprp` avec `hvcC` et `ispe`, puis `mdat`). Il l'écrit dans un fichier temporaire et vérifie que notre lecture suivie de `decode` égale le lecteur HEIF et le décodeur de ffmpeg.
- Un quatrième test vérifie qu'une image clé abîmée donne `Error::Decode`.

Ces tests ont besoin du programme ffmpeg dans le PATH. Sans lui, ils échouent : ils ne sont jamais sautés. C'est la règle de la porte de merge pour cargo. La porte lance `cargo test` sur chaque crate de `native/` qu'une branche touche.

Les vrais fichiers HEIC, lus seulement, jamais copiés (données de test d'autres projets de la machine, dont les licences ne permettent pas de copie). Trois photos (1440×960 deux fois, 1596×1064), en 8 bits 4:2:0 : nos échantillons sont identiques à ceux de ffmpeg, octet pour octet. Une quatrième, tronquée, est refusée proprement par la première brique (« an extent runs past the end of the file »).

Les films du disque F: :

Établi. 73 films MKV. Pour les 72 en HEVC ou AVC (41 en 8 bits jusqu'en 1080p, 31 en UHD 10 bits), le programme `picture` donne des échantillons identiques, octet pour octet, à la première image que ffmpeg décode en lisant le film lui-même. Le film en VC-1 est refusé par la première brique, comme voulu. Le script de cette vérification est resté dans le dossier de travail de la session : il lit le disque F:, qui n'est pas dans le dépôt.

Non installés, non lancés : `clippy` et `rustfmt`, absents de la machine, comme pour la première brique.

## Les choix et leurs raisons

Un processus plutôt que des bibliothèques. Rien à installer, pas d'`unsafe`, pas de C dans la construction. Voir plus haut.

Un crate séparé. Le cœur continue de se construire sans C et sans programme externe. La porte de merge teste les deux.

YUV4MPEG comme format d'échange. Son en-tête dit la taille et le format : ffmpeg ne convertit rien et nous n'avons rien à lui dicter.

Une signature plutôt qu'un `trait`. Un seul décodeur existe.

Le test HEIC construit en mémoire. Aucun HEIC copiable n'était disponible, et ce test s'appuie sur le lecteur HEIF de ffmpeg pour la référence.

La conversion Annex B vit dans le crate ffmpeg, pas dans le cœur. Seul FFmpeg en a besoin. Un décodeur à nous lit les unités NAL directement dans leur forme précédée d'une longueur.

Ni rotation, ni assemblage des tuiles, ni conversion de couleur. Ce n'est pas nécessaire pour prouver l'image.

## Ce qui pourrait être amélioré

Chaque point attend un vrai besoin. Aucun n'est fait à l'avance.

- Assembler les tuiles d'une photo en grille.
- Appliquer `irot`.
- Lier libavcodec au lieu de lancer un processus, si la vitesse compte pour la référence.
- Vérifier que ffmpeg n'a pas converti le format de pixel, en comparant avec le chroma et la profondeur de `hvcC`.
- Décoder plus d'une image : c'est la brique suivante.

## Ce qu'un décodeur à nous devra remplacer

Seulement `deckle_playback_ffmpeg::decode`. Il prend la même `KeyFrame` et rend la même `Picture`. Il n'a besoin ni d'Annex B, ni de YUV4MPEG, ni d'un processus : il lit directement les jeux de paramètres de `hvcC` ou `avcC` et les unités NAL précédées de leur longueur.

Interprétation (connaissances générales sur HEVC, non vérifiées contre la norme pour cette note). Pour une image clé HEVC, c'est-à-dire une image intra, il devra :

- lire les jeux de paramètres (VPS, SPS, PPS) et l'en-tête de tranche ;
- décoder le codage entropique CABAC ;
- reconstruire les unités d'arbre de codage (coding tree units) ;
- faire la prédiction intra, la quantification inverse et la transformée inverse ;
- appliquer les filtres en boucle (déblocage, SAO) ;
- recadrer avec la fenêtre de conformité.

La tâche ouverte du projet est « Cartographier les briques d'un décodeur HEVC et audio écrit en Rust, sans FFmpeg, chacune vérifiable contre FFmpeg ». Le test de comparaison est prêt : un `assert_eq!` sur deux `Picture`.

## Pour lire le code dans l'ordre

Une heure suffit si l'on suit cet ordre.

1. `deckle-playback/src/picture.rs` (10 minutes). `Chroma` (un `enum`), `PixelFormat` et `Picture` (des `struct`), puis `samples_len` avec son `match`. Lire les deux tests.
2. `deckle-playback/src/error.rs` (3 minutes). Repérer la variante `Decode` et son message dans `Display`.
3. `deckle-playback-ffmpeg/src/annex_b.rs` et ses tests (12 minutes). D'abord `annex_b`, puis `hvcc` et `avcc`, puis `take`, qui garde toutes les lectures dans les bornes.
4. `deckle-playback-ffmpeg/src/lib.rs` (12 minutes). `decode`, puis `run_ffmpeg` : les trois tubes, le `thread::scope`, la construction de la raison de l'erreur.
5. `deckle-playback-ffmpeg/src/y4m.rs` (10 minutes). `read`, `pixel_format`, `write` et ses trois tests.
6. `deckle-playback-ffmpeg/tests/decode.rs` (10 minutes). Comment un test décode de deux façons et compare. La fonction `heic` en bas construit le fichier HEIC boîte par boîte, comme `tests/heif.rs` de la première brique.
7. `deckle-playback-ffmpeg/src/bin/picture.rs` (optionnel). Le petit programme qui écrit l'image dans un fichier `.png` ou `.y4m`.
