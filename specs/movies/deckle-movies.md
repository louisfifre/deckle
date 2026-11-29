# Browse your films by their posters, as they are on your disk, and watch the one you choose

> Not reviewed.

## Need

### Context of use

1. The [user](../GLOSSARY.md#user) keeps their films as files on a disk of their own computer. They sorted them in folders, one per [genre](GLOSSARY.md#genre), then one per film, and put a [poster](GLOSSARY.md#poster) in each folder. Some films come with [extras](GLOSSARY.md#extra). They watch their films today in another [application](../GLOSSARY.md#application), a player they want to leave. They are learning to write software, and want to understand the player they will use.

### User need

1. The [user](../GLOSSARY.md#user) needs to see their films by their posters, arranged as they arranged them, and to start one in a [gesture](../GLOSSARY.md#gesture), in order to choose and watch a film of their own collection in a player they understand.

### Intended outcome

1. They see their films by their [posters](GLOSSARY.md#poster), in the folders they made, as they are on the disk.
2. From a poster, they reach everything the [film folder](GLOSSARY.md#film-folder) holds to watch: the [film](GLOSSARY.md#film) and its [extras](GLOSSARY.md#extra).
3. One [gesture](../GLOSSARY.md#gesture) starts a film.
4. Looking at their films changes nothing on the disk.
5. The names and the paths of their films stay on their computer and out of every log.
6. In the end, they watch their films in a player of their own, made of parts they wrote one at a time and understand, which they can take to another system of theirs.
7. Later, they choose a film by richer means than the folders, and keep control of the choice.

## Journey

| The user wants to | The product must |
| --- | --- |
| reach their films | take the folder that holds them, which the user chooses, and open its [mosaic](GLOSSARY.md#mosaic) |
| recognise a film or a genre at a glance | show each folder as a grey [cell](GLOSSARY.md#cell) that carries its [poster](GLOSSARY.md#poster) |
| look into a genre | open the mosaic of that [genre](GLOSSARY.md#genre) on a click of its poster |
| see what a film holds | open the [film page](GLOSSARY.md#film-page) on a click of the film's poster: the poster, the [film](GLOSSARY.md#film) and its [extras](GLOSSARY.md#extra) |
| watch the film or an extra | play the file they choose in MPC-HC, until the player of the product exists |
| go back to where they were | show again the mosaic they came from, at the place they left it |
| watch in a player of their own | play the film in the player of the product, built one part at a time |

## Rules

1. [What the product shows is its real state.](../deckle.rules.md)
2. [Everything the product tells the user reaches them with animations off as well.](../deckle.rules.md)
3. [Everything the product tells the user reaches them with colours off as well.](../deckle.rules.md)
4. The product reads the folder of the films and writes nothing in it: it moves, renames and changes no file.
5. The folder of the films is the one the [user](../GLOSSARY.md#user) chooses: no path of their computer is written in the product.
6. The product keeps no state per film: nothing says that a film was seen, and the product serves the same at its first start as after years.
7. No name, title or path of a film is written to the product's log.

## Workflow

### Choosing the folder of the films

When it goes well:

1. At the first start, the [window](../GLOSSARY.md#window) asks for the folder that holds the films, and fills nothing from the disk by itself.
2. Once chosen, the folder opens on its [mosaic](GLOSSARY.md#mosaic), and opens on it again at each start.

Otherwise:

3. The folder cannot be reached, for example because its drive is not connected: the page says so and says to check the drive.

### Moving through the mosaic

When it goes well:

1. The [mosaic](GLOSSARY.md#mosaic) shows the folders of the current folder as they are on the disk, in the order of their names, as a grid of grey [cells](GLOSSARY.md#cell).
2. Each cell carries the [poster](GLOSSARY.md#poster) of its folder. A folder without a poster keeps its grey cell, with the name of the folder.
3. The cells show as soon as the folders are listed; each poster fills its cell once it is read.
4. A click on the cell of a [genre](GLOSSARY.md#genre) opens the mosaic of that genre.
5. A click on the cell of a [film folder](GLOSSARY.md#film-folder) opens its [film page](GLOSSARY.md#film-page).
6. Going back shows the mosaic the [user](../GLOSSARY.md#user) came from, at the place they left it.

Otherwise:

7. A folder holds no folder: its mosaic says that it is empty.

### Opening a film

When it goes well:

1. The [film page](GLOSSARY.md#film-page) shows the [poster](GLOSSARY.md#poster), the name of the [film folder](GLOSSARY.md#film-folder), and its video files: the [film](GLOSSARY.md#film) first, then its [extras](GLOSSARY.md#extra) in the order of their numbers.
2. Each video file has a button that plays it in MPC-HC.
3. Playing a file leaves the film page as it was, so that the [user](../GLOSSARY.md#user) finds it again when they come back.

Otherwise:

4. MPC-HC is not on the computer: the page says so, in place of the buttons.
5. A video file cannot be opened: the page says so for that file, and the other files stay playable.

### Watching a film in Deckle

1. The player of the product is made of deep parts written in Rust, one at a time, so that the [user](../GLOSSARY.md#user) learns each one. The same parts serve later in their own operating system.
2. The player hands the picture and the sound to the devices as they are, does only what the devices cannot do, and shows the whole chain and each thing it does.
3. Once the player plays a film, the [film page](GLOSSARY.md#film-page) plays it in the product instead of MPC-HC.
4. The product is finished when the user watches their films in it instead of MPC-HC.

### Choosing a film by richer means

1. Richer ways to choose a film come later. Each is first drawn as a wireframe in Claude Design or Penpot, from the user's research on film discovery tools that leave the user in control, then written here.
