# See what your mail asks of you and settle it fast, with the rest put away by the sort

> Need pre-reviewed by Louis on 3 December 2026, not validated: read fast, to build from and to improve. Journey, Rules and Workflow are not reviewed; a session aligned them with the Need. [Who settled what](#who-settled-what) and [Open points](#open-points) close the file.

## Need

### Context of use

1. The [user](../GLOSSARY.md#user) owns several [mailboxes](GLOSSARY.md#mailbox) and [aliases](GLOSSARY.md#alias). Every [mail](GLOSSARY.md#mail) arrives at the same level, at the same moment, whatever its importance, and they feel swamped. They come to their mail to see what it asks of them, settle it fast, and leave. They plan their work in a [planning](GLOSSARY.md#planning) of their own.
2. When they want to read a mail or find one again, they do it in a simple client that works like [Deckle Folders](../folders/deckle-folders.md). For now, they answer and write mail in another [application](../GLOSSARY.md#application).

### User need

1. The [user](../GLOSSARY.md#user) needs their [mail](GLOSSARY.md#mail) sorted and ranked, across all their [mailboxes](GLOSSARY.md#mailbox), to see what it asks of them and [settle](GLOSSARY.md#settle) each [request](GLOSSARY.md#request) in one [gesture](../GLOSSARY.md#gesture), in order to stop being swamped by mail that all arrives at the same level.

### Intended outcome

1. The [mail](GLOSSARY.md#mail) is sorted when they ask for it, with one [gesture](../GLOSSARY.md#gesture). The sorting does not need to run in the background.
2. Until they sort, they find their mail in the state they left it.
3. Once sorted, they see the sort, ranked, and not the list of every mail.
4. The mails of one affair come together as one [matter](GLOSSARY.md#matter), even when they do not answer one another.
5. A language model sorts and ranks the mail by rules.
6. What asks something of them stands apart from what only informs them, and both from what they can ignore.
7. What presses comes first.
8. Each matter shows under a short title. Nothing summarises a mail for them.
9. [Settling](GLOSSARY.md#settle) a request takes one gesture: take it on in their [planning](GLOSSARY.md#planning), or drop it. Each gesture can be undone.
10. When a mail calls for an answer, they take it on as a [task](GLOSSARY.md#task) of their own that reminds them to send it, and they send it when they work on that task.
11. Dropping a matter puts its mails in the [trash](GLOSSARY.md#trash) of their mailbox. They undo it from what was done, without a trash to visit.
12. When they need the mail itself, they read it whole, as it was written.
13. They can check what was done, by them and by the [sorting](GLOSSARY.md#sort), and correct the sorting.
14. No mail is deleted without a gesture of theirs, and a doubtful mail is never [put away](GLOSSARY.md#put-away).
15. Nothing that identifies them leaves the machine with the text of a mail.
16. What they are about to touch never moves under their hand, whatever fails or comes back.

## Journey

| The user wants to | The product must |
| --- | --- |
| come back to their mail | show the home as they left it, with nothing sorted until they ask |
| sort their mail | [sort](GLOSSARY.md#sort) it when they press the sort button at the top, and make the home the sort: every [request](GLOSSARY.md#request) of every [mailbox](GLOSSARY.md#mailbox) together, the most pressing first, not the list of every [mail](GLOSSARY.md#mail) |
| recognise a request | show it under a short title, with no summary |
| take it on | turn it into a [task](GLOSSARY.md#task) in their [planning](GLOSSARY.md#planning), on a day it proposes from the [deadline](GLOSSARY.md#deadline) |
| drop it | put its mails in the [trash](GLOSSARY.md#trash) of their mailbox, where the [provider](GLOSSARY.md#provider) deletes them after its own delay |
| change their mind | undo the [gesture](../GLOSSARY.md#gesture) and bring the mails back |
| know what only informs them | show each [notice](GLOSSARY.md#notice) apart from the requests, under a short title, until they dismiss it |
| read the mail itself | show it whole, as written, with every mail of the same [matter](GLOSSARY.md#matter) |
| look at one mailbox or [alias](GLOSSARY.md#alias) | show the same requests kept to it, and say beforehand where something waits |
| check what was done | list what they did and what the sorting did alone, and let them undo either |
| find an older mail | search every mailbox at once |
| end their day of mail | clear what they settled and every notice, in one gesture |
| add a mailbox | sort its recent mail with the others at the next sort |

## Rules

1. [What the product shows is its real state.](../deckle.rules.md)
2. [Everything the product tells the user reaches them with animations off as well.](../deckle.rules.md)
3. [Everything the product tells the user reaches them with colours off as well.](../deckle.rules.md)
4. The [product](../GLOSSARY.md#product) never deletes a [mail](GLOSSARY.md#mail) and never empties a [trash](GLOSSARY.md#trash) by itself.
5. A mail that the [sorting](GLOSSARY.md#sort) is not sure it can [put away](GLOSSARY.md#put-away), or cannot read, waits with the [requests](GLOSSARY.md#request).
6. No text of a mail leaves the machine with a value that identifies the [user](../GLOSSARY.md#user).
7. The product changes nothing in a [mailbox](GLOSSARY.md#mailbox) but moving a mail to its trash and back.
8. The product does not write, answer or forward a mail.
9. The product loads nothing that a mail points to outside itself.
10. What the user is about to touch never moves, whatever fails or comes back.

## Workflow

### Adding a mailbox

When it goes well:

1. Before any [mailbox](GLOSSARY.md#mailbox) exists, the only thing to do is to add one.
2. The [user](../GLOSSARY.md#user) gives its address, a name if they want one, and what lets the [product](../GLOSSARY.md#product) connect to it. Without a name, the mailbox shows its address.
3. The recent [mail](GLOSSARY.md#mail) of the mailbox is [sorted](GLOSSARY.md#sort) with the others at the next sort.
4. Each [alias](GLOSSARY.md#alias) of the mailbox shows apart, named from its address until the user renames it.
5. What lets the product connect is never shown again once it is kept: the product says only whether it keeps one.

Otherwise:

6. The mailbox cannot connect: the product says so, and nothing of it is sorted until it can.

### Sorting the mail

When it goes well:

1. The [user](../GLOSSARY.md#user) starts the [sort](GLOSSARY.md#sort) with a large button in the bar at the top of the [window](../GLOSSARY.md#window). Sorting is also what brings in the new [mail](GLOSSARY.md#mail): nothing is sorted until they ask for it.
2. A setting sorts when the window opens. It is off at first.
3. Until the user sorts, the home of the window shows what it showed when they left it.
4. While it sorts, the [product](../GLOSSARY.md#product) says which [mailbox](GLOSSARY.md#mailbox) it sorts, and each [request](GLOSSARY.md#request) it finds joins the others without moving those already shown.
5. Each new mail goes to exactly one place: a request, a [notice](GLOSSARY.md#notice), or [put away](GLOSSARY.md#put-away) with its reason.
6. A newsletter is never a notice.
7. The mails of one [matter](GLOSSARY.md#matter) are sorted, shown and [settled](GLOSSARY.md#settle) as one. Two mails that share only their sender are two matters.
8. When a new mail joins a matter that still waits, the matter is sorted again from that mail.
9. A mail that arrives for a matter already settled is sorted as a new mail.
10. Opening a matter shows what was sorted before, at once, without sorting anything again.

Otherwise:

11. The [sorting](GLOSSARY.md#sort) is not sure a mail can be put away: the mail waits with the requests.
12. The sorting cannot read a mail, because it holds only images or is encrypted: the mail waits with the requests, with the reason.
13. A sender fails the checks of who they are: their mail waits with the requests, says that its sender is [not verified](GLOSSARY.md#unverified-sender), shows the address in place of the name the sender gave, and can only be dropped.
14. The sorting cannot run: what is already shown stays usable, the product says that the sorting cannot run, and it never says that nothing waits.

### Seeing what waits

When it goes well:

1. After a [sort](GLOSSARY.md#sort), the home of the [window](../GLOSSARY.md#window) is the sort: every [request](GLOSSARY.md#request) of every [mailbox](GLOSSARY.md#mailbox) shows together, the mailboxes mixed, none folded away, however many there are. The home never lists every [mail](GLOSSARY.md#mail).
2. What presses comes first: the requests with a [deadline](GLOSSARY.md#deadline), the nearest first, then the others, the oldest first.
3. Each request shows its short title, whether a mail of it carries a real file, and the two [gestures](../GLOSSARY.md#gesture) that [settle](GLOSSARY.md#settle) it.
4. The [notices](GLOSSARY.md#notice) show apart from the requests, each under its short title with its sender.
5. The [product](../GLOSSARY.md#product) says how many [mails](GLOSSARY.md#mail) it [put away](GLOSSARY.md#put-away), and that number leads to them.
6. With nothing waiting, the product says that nothing is waiting, in a way the [user](../GLOSSARY.md#user) cannot take for something still loading.

Otherwise:

7. A mailbox cannot connect: its requests stay shown and keep their gestures, and the product says which mailbox cannot connect and what to do. A gesture made meanwhile is kept and sent when the mailbox is back; until then, the request says that it waits for it.
8. A mailbox connects again: the product says nothing more than that its requests no longer wait for it.

### Recognising a request

When it goes well:

1. The title of a [request](GLOSSARY.md#request) is short. It is not a summary of the [mail](GLOSSARY.md#mail).
2. The title is written once, when the mail is [sorted](GLOSSARY.md#sort), in the language of the mail, and it does not change from one time to the next.
3. Two requests never show the same title: each carries what tells it apart.
4. A request keeps the title of the mail that asks, even when a later mail of its [matter](GLOSSARY.md#matter) only repeats it.
5. A request has a [deadline](GLOSSARY.md#deadline) only when the text of its mail states one. The day a mail arrived never stands for a deadline; when a mail gives a span of time, the deadline is its end.

### Taking it on

When it goes well:

1. When their [planning](GLOSSARY.md#planning) is connected, one [gesture](../GLOSSARY.md#gesture) on a [request](GLOSSARY.md#request) offers the days of the [task](GLOSSARY.md#task): today, tomorrow, a day they pick, or no day yet. The task is created only once they choose.
2. When the request has a [deadline](GLOSSARY.md#deadline), the [product](../GLOSSARY.md#product) proposes a day before it, never before today, and offers it first. The day follows one fixed rule, with nothing to set.
3. The task holds the title of the request, the text of the [mail](GLOSSARY.md#mail) and its sender.
4. Once the task exists, the mails of the [matter](GLOSSARY.md#matter) go to the [trash](GLOSSARY.md#trash) of their [mailbox](GLOSSARY.md#mailbox), and the matter stays where it was, saying which day the task is for, until the [user](../GLOSSARY.md#user) clears it or ends their day.
5. The product never completes a task: a task is done in the planning.

Otherwise:

6. The planning cannot be reached: a task added meanwhile is kept and created when it is back; until then, the request says that it waits for it, in the same way as a gesture that waits for a mailbox.
7. The planning is not connected: no task can be added, and the product says why, in a way the user can dismiss.

### Dropping it

When it goes well:

1. One [gesture](../GLOSSARY.md#gesture) says that nothing is to be done: the mails of the [matter](GLOSSARY.md#matter) go to the [trash](GLOSSARY.md#trash) of their [mailbox](GLOSSARY.md#mailbox), and the mailbox then holds only what waits, in every other [application](../GLOSSARY.md#application) too.
2. The matter stays where it was, saying that it went to the trash, until the [user](../GLOSSARY.md#user) clears it or ends their day.
3. The [provider](GLOSSARY.md#provider) deletes what stays in its trash after its own delay.

Otherwise:

4. A gesture would send a [mail](GLOSSARY.md#mail) to the trash for the first time: the [product](../GLOSSARY.md#product) says once where it goes and what the provider does with it, and the gesture happens only if they accept.

### Changing their mind

When it goes well:

1. Every [gesture](../GLOSSARY.md#gesture) that [settles](GLOSSARY.md#settle) a [matter](GLOSSARY.md#matter) can be undone, on the matter itself or from what was done.
2. Undoing brings the [mails](GLOSSARY.md#mail) back from the [trash](GLOSSARY.md#trash) to their [mailbox](GLOSSARY.md#mailbox), removes the [task](GLOSSARY.md#task) when one was created, and gives the matter its gestures back.
3. A touch that lands on a matter the instant after a gesture changed it does nothing: a gesture is never undone by the touch that follows it by mistake.

### Reading the mail itself

When it goes well:

1. The [user](../GLOSSARY.md#user) opens a [matter](GLOSSARY.md#matter) from where it waits or from what was done. It shows the title of the matter, with the two [gestures](../GLOSSARY.md#gesture) that [settle](GLOSSARY.md#settle) it, where they stand on the matter.
2. It gives the sender with their real address, and the day and time the [mail](GLOSSARY.md#mail) arrived.
3. It shows the text of the latest mail whole, as written. The [product](../GLOSSARY.md#product) restyles nothing of it and rewrites nothing.
4. It shows the files really attached to that mail, and one gesture opens each in the [application](../GLOSSARY.md#application) the [system](../GLOSSARY.md#system) uses for its kind. An image that belongs to the text of the mail is never shown as a file.
5. Every mail of the matter shows beside it, the newest first, each with its day, its sender, and whether it carries a file. One gesture shows another of them in its place, and the product says when the mail shown is not the latest, with a way back to it.
6. A mail of the user's own, sent from elsewhere in the same matter, shows among them as theirs.
7. Going back finds what waits as they left it.

Otherwise:

8. A mail has no text: the product says so where the text would be.
9. The [mailbox](GLOSSARY.md#mailbox) cannot connect and the mail cannot be shown: the product says so where the text would be, and keeps the rest.

### Looking at one mailbox

When it goes well:

1. Each [mailbox](GLOSSARY.md#mailbox) shows the name the [user](../GLOSSARY.md#user) gave it, or its address, and its [aliases](GLOSSARY.md#alias) show with it.
2. Each mailbox and each alias says how many [matters](GLOSSARY.md#matter) wait in it, and says nothing when none waits. Nothing counts what was [settled](GLOSSARY.md#settle) or [put away](GLOSSARY.md#put-away).
3. Choosing a mailbox or an alias shows the same [requests](GLOSSARY.md#request) and [notices](GLOSSARY.md#notice), kept to it.
4. The user renames a mailbox or an alias where it shows.

Otherwise:

5. A mailbox cannot connect: it says so where it shows, without moving anything around it.

### Checking what was done

When it goes well:

1. What was done shows in two parts, one at a time: what the [user](../GLOSSARY.md#user) did, and what the [sorting](GLOSSARY.md#sort) did alone. In each part, what was done is grouped by day, the newest first.
2. In the user's part, each line says in words what happened, and can be undone.
3. In the sorting's part, each [mail](GLOSSARY.md#mail) has its own line, with the reason it was [put away](GLOSSARY.md#put-away), and can be undone.
4. Undoing what the sorting did brings the mail back as a [request](GLOSSARY.md#request), and the sorting takes it as a correction: the next mails of the same kind from the same sender are sorted with it.
5. A line that was undone stays, and says that its [matter](GLOSSARY.md#matter) waits again.
6. Every line opens its matter.

Otherwise:

7. Nothing was done yet: each part says that what will be done shows there.

### Finding an older mail

When it goes well:

1. One search looks in the senders, the titles and the text of the [mails](GLOSSARY.md#mail) of every [mailbox](GLOSSARY.md#mailbox), and answers as the [user](../GLOSSARY.md#user) types.
2. The search is the same wherever they are.

### Ending the day

When it goes well:

1. The [user](../GLOSSARY.md#user) dismisses one [notice](GLOSSARY.md#notice), or all of them in one [gesture](../GLOSSARY.md#gesture). A dismissed notice is [settled](GLOSSARY.md#settle): its [mail](GLOSSARY.md#mail) goes to the [trash](GLOSSARY.md#trash).
2. A notice stays until it is dismissed or the day is ended, or until a later mail of its [matter](GLOSSARY.md#matter) replaces it.
3. One gesture ends the day: the matters already settled and every notice go. When every [request](GLOSSARY.md#request) is settled, ending the day is what the [product](../GLOSSARY.md#product) puts forward.
4. A mail the [sorting](GLOSSARY.md#sort) [put away](GLOSSARY.md#put-away) goes to the trash when the user ends the day, not before.

### Keeping a mailbox

When it goes well:

1. Each [mailbox](GLOSSARY.md#mailbox) has its options in one place: its name, its connection, whether its [aliases](GLOSSARY.md#alias) show apart, and its removal.
2. The [product](../GLOSSARY.md#product) says whether each mailbox is connected, and whether the [planning](GLOSSARY.md#planning) is.
3. The [user](../GLOSSARY.md#user) removes a mailbox after a confirmation.

## How Deckle answers, a sample on two lines

### 1.3.1 Sorted when they ask

1. The [product](../GLOSSARY.md#product) [sorts](GLOSSARY.md#sort) only when the [user](../GLOSSARY.md#user) asks: with the sort button, or when the [window](../GLOSSARY.md#window) opens if they turned that setting on. It keeps what it found: where each [mail](GLOSSARY.md#mail) goes, its title, its [deadline](GLOSSARY.md#deadline) and its [matter](GLOSSARY.md#matter).
2. A [mailbox](GLOSSARY.md#mailbox) added since the last sort is sorted with the others at the next one.
3. Opening the window without sorting shows what was kept, at once; a sort never sorts again a matter that no new mail joined.

### 1.3.15 Nothing that identifies them leaves the machine

1. Only the text of a [mail](GLOSSARY.md#mail) leaves the machine to be [sorted](GLOSSARY.md#sort), cut to what the sorting needs; a file attached to it never does.
2. Before the text leaves, the [product](../GLOSSARY.md#product) replaces in it every value that identifies the [user](../GLOSSARY.md#user).
3. What comes back is shown with those values put back, so that the user reads them whole.

## Who settled what

| Point | Settled by |
| --- | --- |
| The user reads and finds their mail in a simple client that works like Deckle Folders; for now they answer and write elsewhere | Louis, 3 December 2026 |
| Mail all arrives at the same level; the need is to sort and rank it | Louis, 3 December 2026 |
| A language model sorts and ranks the mail by rules | Louis, 3 December 2026 |
| The sort is the user's act, started by a large button in the bar at the top; it is also what brings in new mail; it does not need to run in the background | Louis, 3 December 2026 |
| A setting sorts when the window opens | Louis, 3 December 2026, as a "perhaps"; see the open points |
| That setting is off at first | a session, 3 December 2026, from "it is better to be sure" |
| Until the user sorts, the home stays as they left it; once sorted, the home is the sort, ranked, not the list of every mail | Louis, 3 December 2026 |
| A matter groups the mails of one affair, even when they do not answer one another, and some link must tie them | Louis, 3 December 2026 |
| No summary: a short title per matter | Louis, 3 December 2026 (no summary); a session (the short title), in the Need Louis let go to building |
| Dropping puts the mails in the trash of their mailbox; there is no trash to visit; what was done lets the user undo | Louis, 3 December 2026 |
| When a mail calls for an answer, the user takes it on as a task of their own and sends the answer when they work on that task | Louis, 3 December 2026 |
| Everything else in this file: the rest of the Need, the Journey, the Rules, the Workflow and the sample | sessions, before 3 December 2026, while the file was marked not reviewed; aligned with the points above by a session on 3 December 2026 |

## Open points

Louis thought these aloud or has not thought them through yet, or a session raised them against his words. Nothing in this file settles them; where the file already holds something on one, the point says so.

1. One sort across every mailbox at the home, then the same sort for one mailbox when the user chooses it. The Workflow keeps it, as written before; Louis found it "relatively logical" without deciding.
2. Small sessions to improve the rules of the sort.
3. The sort as an interface of its own, apart from the client.
4. The link with the planning, Anytype, in the settings: which space, which type for the tasks, perhaps a type for mail.
5. Testing the sort with Claude first, then locally. Testing with Claude sends the text of mails off the machine, which rule 6 frames.
6. What links the mails of one matter beyond "roughly the same senders": "we will see at that point". The Workflow keeps, as written before, that two mails sharing only their sender are two matters.
7. Understanding each request without opening a mail, as the Need said before, against "no summary": how much a short title may say, such as who asks and by when.
8. Simple actions, but some workflows still to study.
9. How the client works like Deckle Folders: one click opens a mail if Windows is set so, otherwise it selects it; information on the side; a search bar and no address bar; the sort placed apart, above the tree of mailboxes. The Workflow already holds one search across every mailbox and the list of mailboxes with their aliases.
10. The setting that sorts when the window opens: Louis said "perhaps". The file holds it, off at first.
