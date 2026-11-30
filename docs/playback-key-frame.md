---
description: Explains, in French, the first brick of Deckle's playback core (crate deckle-playback) — how the first key frame and its decoder configuration record are taken, still compressed, from an MKV film and an HEIC photo; the formats, the Rust notions the code uses, how it was checked, the choices and the possible improvements, and a reading order for the code.
---

# La première brique du cœur de lecture : la première image clé

Cette note accompagne le code de `native/deckle-playback`. Elle est écrite pour être lue à côté du code, pendant une séance d'une heure. Les chemins sont relatifs à `native/deckle-playback/`, sauf mention contraire.

Deux marques de confiance reviennent dans le texte.

- Établi : lu dans une source (la RFC 9559 pour Matroska ; le code de FFmpeg et de libheif pour HEIF et les enregistrements de configuration, dont les normes ISO sont payantes et n'ont pas été lues) ou vérifié sur de vrais fichiers.
- Choix : une décision prise pour cette brique. Un autre choix aurait marché aussi.

## Ce que fait cette brique

À partir d'un film MKV ou d'une photo HEIC, la brique sort la première image clé, encore compressée, et ce dont son décodeur a besoin pour la lire. Elle ne décode aucun pixel. Elle est écrite en Rust pur, sans dépendance.

Pourquoi cette brique d'abord : c'est la seule pièce commune à tous les chemins de décodage (FFmpeg, D3D12, VA-API, Vulkan), sous Windows comme sous Linux. Quel que soit le décodeur choisi plus tard, il faut d'abord lui donner une image clé et sa configuration. C'est la conclusion de la note de recherche du 30 novembre, dans le hub : `research/deckle-playback-decoding-paths-2026-11-30.md`.

## Les mots

### Les formats

- Un conteneur est un fichier qui range plusieurs flux côte à côte (image, sons, sous-titres) et dit ce qu'est chacun. MKV (Matroska) et HEIF sont des conteneurs.
- Un codec est la méthode qui compresse l'image. Ici : HEVC (H.265) et AVC (H.264).
- Une image clé est une image compressée qui se décode seule, sans avoir besoin d'une autre image. Un film en contient une toutes les quelques secondes. Une photo HEIC n'est faite que d'images clés.
- Une unité NAL (Network Abstraction Layer) est un petit paquet d'un flux H.264 ou H.265. Il y en a une par jeu de paramètres, et une ou plusieurs par tranche d'image. Dans nos conteneurs, chaque unité est précédée de sa longueur en octets.
- L'enregistrement de configuration du décodeur est un petit bloc que le conteneur range une fois, à côté du flux. Il contient les jeux de paramètres (taille de l'image, profondeur de couleur, découpage) et la longueur du champ de taille devant chaque unité NAL. Il s'appelle `hvcC` pour HEVC et `avcC` pour AVC.
- Un élément EBML est l'unité de base de Matroska : un identifiant (ce que c'est), une taille (combien d'octets), puis le contenu. Le contenu est une valeur ou d'autres éléments. Un lecteur qui ne connaît pas un identifiant saute l'élément grâce à la taille.
- Le Segment est le grand élément qui contient tout le film, sauf l'en-tête du fichier. Info, Tracks et les Clusters sont ses enfants.
- Le Cluster est un tronçon de média qui contient quelques secondes de blocs. Il commence par son propre horodatage.
- Un SimpleBlock est un bloc de Cluster qui porte une image, le numéro de sa piste, un horodatage relatif et des drapeaux (dont celui d'image clé).
- Un BlockGroup est un bloc plus riche : il contient un Block (même contenu qu'un SimpleBlock, mais sans drapeau d'image clé) et des informations en plus, dont les ReferenceBlock, qui nomment les blocs dont l'image dépend.
- L'échelle de temps (timestamp scale) est le nombre de nanosecondes que vaut une unité de temps du fichier. Par défaut : un million, soit une milliseconde.
- Un horodatage dit quand l'image est montrée. Dans un MKV, il est écrit en unités de l'échelle de temps.
- Une boîte (box) est la brique de HEIF : une taille, un type de quatre lettres, puis le contenu. Une boîte « complète » ajoute au début un octet de version et trois octets de drapeaux. Une boîte peut contenir d'autres boîtes.
- Un item est une chose rangée dans une photo HEIF : l'image principale, une tuile, une miniature, les données Exif de l'appareil. Chaque item a un numéro.
- Une propriété est une information attachée à un item : sa taille (`ispe`), sa rotation (`irot`), sa couleur (`colr`), la configuration du décodeur (`hvcC`).
- Une tuile (tile) est un morceau de l'image. Une grille (grid) est un item qui dit « l'image est faite de ces tuiles, rangées en lignes et en colonnes ». Les grosses photos sont souvent découpées ainsi.

### Le codec

- La profondeur de bits est le nombre de bits par échantillon : 8 pour une vidéo courante, 10 pour la vidéo HDR.
- Le format de chroma dit comment la couleur est échantillonnée. 4:2:0 veut dire une valeur de couleur pour quatre pixels de luminosité.

### Rust

- Un crate est un paquet de code Rust : une bibliothèque ou un programme. Ici, `deckle-playback` est une bibliothèque et deux petits programmes (`src/bin/`).
- `Result` est le type d'une fonction qui peut échouer : soit `Ok(valeur)`, soit `Err(erreur)`. Le point d'interrogation `?` après un appel veut dire « si cela a échoué, rends l'erreur à celui qui m'a appelé ». Voir `src/error.rs` pour `Result` et pour l'erreur du crate.
- Un `enum` est un type qui vaut l'une de plusieurs variantes, chacune pouvant porter des données. `Codec` dans `src/key_frame.rs` vaut `Hevc` ou `Avc`. `Error` dans `src/error.rs` a une variante par sorte d'échec.
- Un `struct` est un type qui groupe plusieurs champs nommés. `KeyFrame` en est un.
- `&[u8]` est une vue sur des octets qui appartiennent à quelqu'un d'autre, sans les copier. `Vec<u8>` est une suite d'octets qui appartient à celui qui la tient, et qui peut grandir.
- L'emprunt (borrow) est ce que fait `&` : on prête une vue, on ne donne pas la propriété. Le compilateur vérifie que la vue ne survit pas aux octets. Dans `src/heif/reader.rs`, `BoxRef<'a>` garde une vue dans le fichier lu en mémoire ; le `'a` dit « cette vue vit au plus aussi longtemps que le fichier ».
- `Read + Seek` est l'exigence « une source dont on peut lire les octets et dans laquelle on peut se déplacer ». Un fichier, ou un tampon en mémoire, la remplit. Voir `first_key_frame` dans `src/matroska/key_frame.rs`.
- `unsafe` est le mot qui, en Rust, lève certaines vérifications du compilateur sur la mémoire. Ce crate l'interdit (`#![forbid(unsafe_code)]` dans `src/lib.rs`).
- Un fixture de test est un fichier préparé d'avance que les tests lisent. Ici : `tests/fixtures/`.

## La forme commune : `KeyFrame`

`KeyFrame` est dans `src/key_frame.rs`. Il tient trois choses.

- `codec` : `Hevc` ou `Avc`.
- `decoder_config` : l'enregistrement de configuration, tel que le conteneur le range.
- `data` : l'image elle-même, c'est-à-dire ses unités NAL, chacune précédée de sa longueur, telles que le conteneur les range.

Pourquoi une seule forme. Un film MKV et une photo HEIC finissent dans la même chose. La brique suivante, le décodage avec FFmpeg, prend donc un seul type, quel que soit le fichier d'origine. Elle pourra être remplacée sans toucher aux lecteurs de conteneurs.

Établi : FFmpeg demande exactement ces deux éléments. Sa configuration du décodeur s'appelle « extradata », et c'est notre `decoder_config`. Ce qu'il décode s'appelle « packet », et c'est notre `data`. Cette correspondance sert de test de forme : `KeyFrame` n'a ni plus ni moins que ce que le décodeur demande.

## Le chemin dans un MKV

Le code est dans `src/matroska/key_frame.rs`, fonction `first_key_frame`. Les identifiants des éléments sont dans `src/matroska/ids.rs`. La lecture d'un élément est dans `src/ebml/element.rs` (`ElementReader`).

Le fichier est lu comme un flux, avec seulement des lectures et des sauts : on ne charge jamais le film. La lecture s'arrête à la première image clé. Un film de 60 Go coûte donc quelques kilo-octets de lecture.

Les étapes, dans l'ordre où le code les fait.

1. L'en-tête EBML (`read_ebml_header` dans `src/matroska/description.rs`). Tout fichier EBML commence par un élément d'identifiant `0x1A45DFA3`. Il contient le DocType, le type de document. Si ce n'est ni `matroska` ni `webm`, l'erreur est `NotMatroska`. Les identifiants et les tailles sont écrits en entiers de longueur variable : le premier octet dit, par le nombre de zéros avant son premier un, combien d'octets l'entier prend. Voir `src/ebml/vint.rs`.
2. Le Segment (`find_segment`). On saute ce qui n'est pas lui, on entre dans lui. Un élément dont la taille est « inconnue » (tous les bits à un) va jusqu'à la fin de son parent : c'est le cas des films écrits au fil de l'eau.
3. Info. On y lit l'échelle de temps (`read_info`). Si le fichier n'en écrit pas, la valeur est un million de nanosecondes (`DEFAULT_TIMESTAMP_SCALE`), ce que dit la spécification.
4. Tracks (`read_video_track`, qui appelle `read_tracks` dans `src/matroska/track.rs`). On prend la première piste de type vidéo. Choix : la première seulement. On y lit le CodecID, qui dit le codec, et le CodecPrivate, qui est l'enregistrement de configuration. Dans un MKV, le CodecPrivate d'une piste HEVC est un `hvcC` et celui d'une piste AVC est un `avcC`, sans rien autour. Établi par la spécification et par le code de FFmpeg (`hvcc_write` dans `libavformat/hevc.c`, `ff_isom_write_avcc` dans `avc.c`).
5. Les Clusters. Pour chacun, `search_cluster` lit d'abord l'horodatage du Cluster, puis les blocs un à un, sans rien garder de ce qui ne sert pas. Les éléments inconnus sont sautés.

Comment une image clé est reconnue.

- Un SimpleBlock : le bit `0x80` de ses drapeaux est la marque d'image clé (`KEY_FRAME_FLAG`). Établi par RFC 9559.
- Un BlockGroup : son Block n'a pas de drapeau. La règle est qu'un Block sans aucun ReferenceBlock ne dépend d'aucun autre : c'est une image clé. Voir `read_key_block_of_group`. Établi par RFC 9559.

Un bloc commence par le numéro de piste (écrit comme une taille EBML), puis l'horodatage relatif sur deux octets signés, puis un octet de drapeaux, puis l'image (`Block::parse`). Si le numéro n'est pas celui de la piste vidéo, on passe au bloc suivant.

L'horodatage. La formule de la spécification est : (horodatage du Cluster + horodatage relatif du bloc) × échelle de temps. Un exemple, celui du test `timestamp_adds_the_cluster_and_the_block_and_applies_the_scale` dans `tests/key_frame.rs` : le Cluster dit 10, le bloc dit −3, l'échelle est 500 000 ns. 10 − 3 = 7 unités, 7 × 500 000 = 3 500 000 ns, soit 3,5 ms. Le résultat est un nombre de nanosecondes depuis le début du film.

Ce qui est refusé, et pourquoi. Chaque refus est une erreur `Unsupported` (« pas encore lu »), jamais un mauvais résultat.

- Un autre codec que HEVC ou AVC (`V_VP9`, VC-1…) : on ne saurait pas dire à quel décodeur donner l'image. Choix de la brique : ces deux codecs sont ceux de 70 des 71 films du disque F:, et le HEVC est celui des photos HEIC.
- Une piste compressée ou chiffrée (zlib, bzlib, LZO, plusieurs transformations à la suite) : les octets du bloc ne sont pas ceux de l'image. Seule la suppression d'en-tête est défaite (voir plus bas).
- Une image « laced » : le bloc contient plusieurs images collées (lacing). Cela ne se voit pas dans les films vidéo courants. Le code refuse plutôt que de deviner où une image s'arrête.

La suppression d'en-tête (header stripping, ContentCompAlgo 3 dans la spécification). Un fichier peut retirer de chaque image les mêmes premiers octets et les écrire une fois dans la piste. Le lecteur les remet devant chaque image (`ContentEncoding::HeaderStripping` dans `track.rs`, et la ligne `[video.stripped_header, &block.frame].concat()` dans `search_cluster`). Elle a été ajoutée parce qu'un vrai film en avait besoin, voir plus bas.

Deux limites de taille protègent la mémoire : 1 Mio pour un CodecPrivate ou un en-tête supprimé (`MAX_CODEC_PRIVATE_LENGTH`), 256 Mio pour un bloc (`MAX_BLOCK_LENGTH`). Un fichier abîmé peut annoncer une taille énorme. Sans limite, le lecteur la réserverait en mémoire et le programme tomberait. Avec la limite, l'erreur est `Malformed`.

Si les Clusters arrivent avant la liste des pistes, le lecteur répond `TracksNotFound`. La spécification permet de ranger la liste en fin de fichier ; ce lecteur ne la cherche pas là.

## Le chemin dans un HEIC

Le code est dans `src/heif.rs` (`primary_picture`) et `src/heif/reader.rs` (le lecteur de boîtes).

Un HEIC est un conteneur de boîtes. Chaque boîte a une taille sur quatre octets, un type de quatre lettres, puis son contenu. Une taille de 1 veut dire que la vraie taille suit sur huit octets. Une taille de 0 veut dire « jusqu'à la fin de la boîte parente » (`Cursor::next_box`). Chaque lecture est bornée : si une boîte dépasse son parent, l'erreur est `Malformed` avec l'octet du fichier, pas un plantage.

Pourquoi tout le fichier est lu en mémoire (`primary_picture_file` : `std::fs::read`), à la différence du MKV. Une photo pèse quelques mégaoctets. Et les boîtes se renvoient les unes aux autres par des décalages dans le fichier : suivre ces renvois est bien plus simple avec tous les octets sous la main. Choix.

Les étapes (`read_meta`).

1. `ftyp`. La première boîte du fichier dit sa famille : une marque principale et des marques compatibles. On accepte `heic`, `heix` ou `mif1`. Sinon : `NotHeif`, avec la marque trouvée.
2. `meta`. Elle contient toute la description de la photo. Établi sur un vrai fichier HEIC : `meta` est une boîte complète (version et drapeaux avant ses enfants). C'est pourquoi `children.full()` précède la lecture de ses enfants.
3. `pitm`, l'item principal. C'est le numéro de l'item que le lecteur d'images montre. Sans lui : `Malformed`.
4. `iinf`, la liste des items et de leur type : `hvc1` (une image HEVC), `grid` (une grille), `Exif`, etc. Le code garde le numéro et le type (`read_iinf`). Seuls les types `hvc1` et `grid` servent.
5. `iloc`, l'emplacement des octets de chaque item (`read_iloc`). Un item est fait d'une ou plusieurs extensions (extents) : un décalage et une longueur. La méthode de construction dit où est le décalage : 0, dans le fichier ; 1, dans la boîte `idat` de `meta`. Les octets des extensions sont mis bout à bout (`Meta::item_data`). Une extension qui dépasse la fin du fichier est refusée : « an extent runs past the end of the file ». Les tailles des champs (0, 4 ou 8 octets) sont données par la boîte elle-même, d'où `Cursor::uint`.
6. `iprp`, qui contient `ipco` et `ipma`. `ipco` est la liste des propriétés, numérotées à partir de 1. `ipma` associe à chaque item les numéros de ses propriétés (`read_ipma`). Le bit du haut de chaque numéro dit « essentielle » ; il n'est pas utile ici et il est ignoré. Les propriétés lues :
   - `hvcC` : la configuration du décodeur. Son contenu est copié dans `decoder_config`.
   - `ispe` : la largeur et la hauteur de l'image entière.
   - `irot` : la rotation à appliquer pour l'affichage, en tours de 90°. Établi : le sens est antihoraire, d'après le commentaire de FFmpeg.
   - `colr` : la couleur, soit des codes (`nclx` : primaires, transfert, matrice, plage complète ou limitée), soit un profil ICC.
7. `iref`, les références entre items (`read_iref`). Seule la référence `dimg` (« derived image ») est lue : elle dit de quels items une image dérivée est faite.

La grille. Si l'item principal est de type `grid`, ses octets sont une petite description : une version (0 seule est connue), des drapeaux, le nombre de lignes moins un, le nombre de colonnes moins un. La suite (la taille de sortie) n'est pas lue : on prend `ispe`. La liste des tuiles vient de `dimg`. Les tuiles sont données ligne par ligne, et le code garde cet ordre dans `HeifPicture::tiles`. Le nombre de tuiles doit être lignes × colonnes, sinon c'est `Malformed`. Chaque tuile doit être de type `hvc1`, sinon `Unsupported`. Une photo en un seul morceau est traitée comme une grille d'une ligne et d'une colonne.

Chaque tuile devient un `KeyFrame` (`Meta::tile`) : codec `Hevc`, la propriété `hvcC` de la tuile, et ses octets. Le décodage de chaque tuile et l'assemblage ne sont pas de cette brique.

## Ce que dit l'enregistrement hvcC

Le code est dans `src/hevc.rs`, fonction `parse`. Établi : la disposition est celle qu'écrit FFmpeg (`hvcc_write`), et les films HEVC de F: la confirment (leurs pistes en 10 bits se lisent bien en 10 bits). La norme elle-même, ISO/IEC 14496-15, n'a pas été lue. L'enregistrement commence par une partie fixe de 23 octets. Le code en lit quatre valeurs.

- Octet 16, deux bits de poids faible : le format de chroma (0 monochrome, 1 en 4:2:0, 2 en 4:2:2, 3 en 4:4:4).
- Octet 17, trois bits de poids faible, plus 8 : la profondeur de bits de la luminosité.
- Octet 18, trois bits de poids faible, plus 8 : la profondeur de bits de la couleur.
- Octet 21, deux bits de poids faible, plus 1 : la longueur du champ de taille devant chaque unité NAL (de 1 à 4 octets).

Les bits au-dessus de chaque valeur sont réservés et les écrivains les mettent à un : le masque (`& 0b111`) les enlève.

Pourquoi cela suffit ici. La brique n'a pas à connaître la taille exacte de l'image ni le profil pour passer l'image au décodeur : FFmpeg lit lui-même les jeux de paramètres qui suivent la partie fixe. La brique a besoin de deux choses : savoir si la vidéo est en 8 ou 10 bits (le décodeur et le format de sortie en dépendent), et savoir comment l'image est découpée en unités NAL. Lire le SPS (le jeu de paramètres de séquence) bit à bit serait beaucoup plus de code, pour ce qu'on n'utilise pas. Choix.

Il n'y a pas de lecteur de `avcC` : le programme `key_frame` n'affiche la profondeur et le chroma que pour HEVC.

## Comment c'est vérifié

Il y a 39 tests dans le crate, tous verts (dont 20 de la brique précédente, qui décrit un MKV). Ni `clippy` ni `rustfmt` ne sont installés sur la machine, et rien n'a été installé : la mise en forme et ces avertissements n'ont donc pas été vérifiés.

Les films (`tests/key_frame.rs`).

- Deux fichiers MKV sont dans `tests/fixtures/` : `hevc-10bit.mkv` et `avc.mkv`. Ils ont été faits par FFmpeg 9.0.2 à partir d'une mire de test de 64×64 pixels, d'une demi-seconde. À côté de chacun, `*.key-frame.bin` est la première image que FFmpeg lui-même en extrait. Le test compare nos octets à ceux-là, un par un. La commande qui les a faits est dans le commentaire du test.
- D'autres tests construisent de petits MKV en mémoire, avec les fonctions de `tests/support/mod.rs`, pour les cas que FFmpeg n'écrit pas : un BlockGroup avec ou sans ReferenceBlock, l'échelle de temps, le codec refusé, la piste compressée, l'en-tête supprimé.

Les photos (`tests/heif.rs`). Aucun outil de la machine n'écrit de HEIC. Les tests construisent donc les fichiers en mémoire, boîte par boîte (`boxed`, `full_box`, `iloc`…). Cela vérifie la lecture contre notre compréhension de la spécification, pas contre un autre logiciel. Les deux fichiers réels ci-dessous complètent ce point. Un test coupe aussi un fichier à toutes les longueurs possibles et vérifie que le lecteur ne plante jamais.

Les vrais fichiers. Le programme `key_frame` (`src/bin/key_frame.rs`) affiche la première image clé d'un fichier, et `--out` écrit ses octets pour les comparer.

- Sur le disque F: : 71 films (40 en H.264 8 bits, 30 en HEVC 10 bits, 1 en VC-1). Pour 70 d'entre eux, `key_frame` donne exactement le premier paquet que lit ffprobe : même horodatage, même taille, même SHA-256 des octets, marqué image clé, même codec, et pour HEVC la même profondeur (10 bits). Le film en VC-1 est refusé volontairement (« neither HEVC nor AVC »).
- Un film H.264 en 720p stocke chaque image sans son premier octet, un zéro, écrit une fois dans la piste : c'est la suppression d'en-tête. Au premier passage, le lecteur l'a refusé. Le support a été ajouté (une vingtaine de lignes) parce qu'un vrai film le demandait. Il a alors donné les mêmes octets que ffprobe. C'est l'exemple de la règle « rien à l'avance, on ajoute quand un vrai fichier le demande ».
- Il n'y a pas de HEIC sur F:. Deux vrais fichiers HEIC ont été trouvés sur la machine, dans les données de test d'autres projets. Ils ont été lus seulement, jamais copiés (leurs licences ne le permettent pas). Une photo en un morceau, 1440×960 : sa tuile est identique à celle de ffprobe (289 408 octets, même SHA-256, 8 bits). Une photo en grille de 48 tuiles de 512×512, coupée à 50 000 octets : le lecteur la refuse proprement avec « an extent runs past the end of the file », sans planter.

Ce que ces vérifications ne couvrent pas : une photo en grille complète comparée à un autre outil, une photo avec rotation sur un vrai fichier, un film dont la première image clé n'est pas au début.

## Les choix et leurs raisons

Aucune dépendance. `Cargo.toml` n'en a pas, et le commentaire dit pourquoi : chaque format est lu par du code écrit ici, pour que chaque étape du fichier à la sortie puisse être suivie. Cela coûte du code (le lecteur EBML, le lecteur de boîtes) et gagne la compréhension.

Aucun `unsafe`. Un fichier est une entrée non fiable. La lecture ne doit jamais pouvoir toucher une mémoire qu'on ne lui a pas donnée. Les erreurs de lecture deviennent des `Err`, jamais un plantage de mémoire.

Seulement HEVC et AVC. Ce sont les codecs de 70 des 71 films de F: et des photos HEIC. Tout le reste répond `Unsupported`.

La première piste vidéo seulement. C'est aussi ce que fait Media Foundation, le système de lecture de Windows (établi, note de recherche). Qu'un film ait rarement deux pistes vidéo est une interprétation : aucun film de F: n'a été compté pour cela.

Pas de Cues. Les Cues sont l'index d'un MKV, qui permet de sauter à un instant. Pour la première image clé, la lecture dans l'ordre suffit.

Les limites de taille : 1 Mio pour un CodecPrivate ou un en-tête supprimé, 256 Mio pour un bloc, 64 Kio pour un texte. Une taille lue dans un fichier abîmé peut valoir des milliards d'octets. Si le lecteur la réservait en mémoire, un fichier de quelques octets ferait tomber le programme. Une limite transforme cela en erreur. Les valeurs sont larges devant les fichiers réels : une image clé UHD pèse quelques mégaoctets.

Lecture en mémoire pour les HEIC, en flux pour les MKV. Raisons plus haut.

`imir` et `clap` ne sont pas lus. `imir` est un miroir et `clap` un recadrage. Aucun fichier vu n'en avait besoin.

La couleur et la rotation sont lues alors que le décodage n'en a pas besoin : elles sont dans `HeifPicture` parce que la brique suivante, qui affichera, en aura besoin sans devoir relire le fichier.

## Ce qui pourrait être amélioré

Chaque point ci-dessous attend un vrai fichier qui en a besoin. Aucun n'est fait à l'avance.

- Les Cues, pour aller à un instant précis d'un film sans lire tout ce qui précède.
- Les blocs « laced », s'il existe un film vidéo qui en écrit.
- D'autres formes de suppression d'en-tête ou de compression de piste, si un film en demande.
- Les propriétés `imir` (miroir) et `clap` (recadrage) des photos.
- L'item miniature (thumbnail) d'une photo.
- Les photos AVIF, qui sont du HEIF avec des images AV1 au lieu d'HEVC. Le lecteur de boîtes servirait tel quel ; il faudrait un troisième `Codec`.
- La lecture du SPS, si la brique suivante a besoin de la taille ou du profil exacts avant de lancer le décodeur.
- Un horodatage exact : le temps de la première image montrée peut différer de celui du bloc (retard du codec, `CodecDelay`). Pour l'image clé du début, l'horodatage donné est celui du bloc, comme ffprobe.
- Une liste des pistes en fin de fichier (voir `TracksNotFound`).
- Une couverture plus large des vrais HEIC : une grille complète, une rotation, un fichier venu d'un autre appareil.

## Pour lire le code dans l'ordre

Une heure suffit si l'on suit cet ordre et que l'on saute ce qui est marqué optionnel.

1. `src/key_frame.rs` (5 minutes). Le but de la brique, en 30 lignes. Lire `Codec` (un `enum`) et `KeyFrame` (un `struct`).
2. `src/error.rs` (5 minutes). Les six sortes d'échec que la brique distingue. Repérer `type Result<T>` et l'`impl From<io::Error>` : c'est lui qui permet au `?` de convertir une erreur de lecture du système.
3. `src/hevc.rs` (5 minutes). Le plus petit fichier avec de la logique : quatre lectures d'octets avec des masques. Lire ses deux tests, ils montrent la forme d'un test Rust.
4. `src/ebml/vint.rs` puis `src/ebml/element.rs` (15 minutes). Comment lire un identifiant et une taille de longueur variable, et comment `ElementReader` garde sa position pour que toute erreur dise l'octet fautif. Repérer `read_header`, `skip`, `read_bytes` et sa limite.
5. `src/matroska/key_frame.rs` (15 minutes). Le cœur du chemin MKV : `first_key_frame`, `search_cluster`, `read_key_block_of_group`, `Block::parse`. Puis, si le temps le permet, la partie de `src/matroska/track.rs` qui lit `CodecPrivate` et les encodages de contenu (optionnel : `description.rs` est la brique précédente).
6. `tests/key_frame.rs` (5 minutes). Comment un test fabrique un petit MKV en mémoire, et comment il compare à FFmpeg.
7. `src/heif/reader.rs` puis `src/heif.rs` (15 minutes, à garder pour une seconde séance si besoin). D'abord `Cursor` et `next_box`, puis `read_meta` et chaque `read_*`, puis `primary_picture`. `tests/heif.rs` montre à quoi ressemble un fichier HEIC, boîte par boîte.
8. `src/bin/key_frame.rs` (optionnel). Le petit programme qui a servi aux vérifications sur les vrais fichiers.
