# Browse your films by their posters and watch the one you choose

> Not reviewed.

## Need

### Context of use

1. The [user](../GLOSSARY.md#user) keeps their films as files on a disk of their own computer. Each film is in a folder of its own, with a [poster](GLOSSARY.md#poster), and the folders of all their films sit side by side in the one folder that holds them all. They group their films by [tags](../folders/GLOSSARY.md#tag), which they give by hand for now. They reach their files through [Deckle Folders](../folders/deckle-folders.md). Some films come with [extras](GLOSSARY.md#extra). They watch their films today in another [application](../GLOSSARY.md#application), a player they want to leave. They are learning to write software, and want to understand the player they will use.

### User need

1. The [user](../GLOSSARY.md#user) needs to see their films by their posters, grouped as they choose, and to start one in a [gesture](../GLOSSARY.md#gesture), in order to choose and watch a film of their own collection in a player they understand.

### Intended outcome

1. They see their films by their [posters](GLOSSARY.md#poster), in the order of their names or grouped by their [tags](../folders/GLOSSARY.md#tag).
2. From a poster, they reach everything the [film folder](GLOSSARY.md#film-folder) holds to watch: the [film](GLOSSARY.md#film) and its [extras](GLOSSARY.md#extra).
3. One [gesture](../GLOSSARY.md#gesture) starts a film.
4. Looking at their films changes nothing on the disk.
5. In the end, they watch their films in a player of their own, made of parts they wrote one at a time and understand, which they can take to another system of theirs.
6. Later, they choose a film by richer means than their tags, and keep control of the choice.

## Journey

| The user wants to | The product must |
| --- | --- |
| reach their films | open the [mosaic](GLOSSARY.md#mosaic) of the folder that holds them, from [Deckle Folders](../folders/deckle-folders.md) for now |
| recognise a film at a glance | show each [film folder](GLOSSARY.md#film-folder) as a grey [cell](GLOSSARY.md#cell) that carries its [poster](GLOSSARY.md#poster) |
| find a film of a kind | group the films by [tag](../folders/GLOSSARY.md#tag) |
| see what a film holds | open the [film page](GLOSSARY.md#film-page) on a click of the film's poster: the poster, a large play button, and its [extras](GLOSSARY.md#extra) |
| watch the film or an extra | play the file they choose in MPC-HC, until the player of the product exists |
| go back to where they were | show again the mosaic they came from, at the place they left it |
| watch in a player of their own | play the film in the player of the product, built one part at a time |

## Rules

1. [What the product shows is its real state.](../deckle.rules.md)
2. [Everything the product tells the user reaches them with animations off as well.](../deckle.rules.md)
3. [Everything the product tells the user reaches them with colours off as well.](../deckle.rules.md)
4. The product reads the folder of the films and writes nothing in it: it moves, renames and changes no file.
5. Nothing says that a film was seen.

## Workflow

### Reaching the films

When it goes well:

1. For now, the [user](../GLOSSARY.md#user) reaches their films through [Deckle Folders](../folders/deckle-folders.md): the folder that holds them is a folder they added there, and it shows its [film folders](GLOSSARY.md#film-folder) by their [posters](GLOSSARY.md#poster). Later, the product opens on this folder by itself; only this way in changes.

Otherwise:

2. The folder cannot be reached, for example because its drive is not connected: the page says so and says to check the drive.

### Moving through the mosaic

When it goes well:

1. The [mosaic](GLOSSARY.md#mosaic) shows the [film folders](GLOSSARY.md#film-folder), in the order of their names, as a grid of grey [cells](GLOSSARY.md#cell).
2. Each cell carries the [poster](GLOSSARY.md#poster) of its folder. A folder without a poster keeps its grey cell, with the name of the folder.
3. The cells show as soon as the folders are listed; each poster fills its cell once it is read.
4. The [user](../GLOSSARY.md#user) groups the films by [tag](../folders/GLOSSARY.md#tag): one section per tag, and a film with two tags shows in both sections.
5. A click on a cell opens the [film page](GLOSSARY.md#film-page) of its film folder.
6. Going back shows the mosaic the user came from, at the place they left it.

Otherwise:

7. The folder holds no film folder: the mosaic says that it is empty.

### Opening a film

When it goes well:

1. The [film page](GLOSSARY.md#film-page) shows the least text it can: the [poster](GLOSSARY.md#poster), with no name beneath it, and a large play button that plays the [film](GLOSSARY.md#film) in MPC-HC.
2. Beneath them, a row of thumbnails, one per [extra](GLOSSARY.md#extra), in the order of their numbers; a click on one plays it. A film without extras shows no row.
3. The page shows no technical label.
4. Playing a file leaves the film page as it was, so that the [user](../GLOSSARY.md#user) finds it again when they come back.

Otherwise:

5. MPC-HC is not on the computer: the page says so, in place of the play button.
6. A video file cannot be opened: the page says so for that file, and the other files stay playable.

### Watching a film in Deckle

1. The player of the product is made of deep parts written in Rust, one at a time, so that the [user](../GLOSSARY.md#user) learns each one. The same parts serve later in their own operating system.
2. The player hands the picture and the sound to the devices as they are, does only what the devices cannot do, and shows the whole chain and each thing it does.
3. Once the player plays a film, the [film page](GLOSSARY.md#film-page) plays it in the product instead of MPC-HC.
4. The product is finished when the user watches their films in it instead of MPC-HC.

### Choosing a film by richer means

1. Richer ways to choose a film come later. The first fills the [tags](../folders/GLOSSARY.md#tag) of a film with the categories of Letterboxd, in place of the user's hand.
2. Each richer way is first drawn as a wireframe in Claude Design or Penpot, from the user's research on film discovery tools that leave the user in control, then written here.
