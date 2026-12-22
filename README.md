# Household

Household keeps your shopping list, your week plan, your stock and your recipes where everybody at home can reach them: on the phone in the kitchen or in any browser, on your own server. In the app it is called **Haushalt**, and the app speaks German and English.

## What it does today

- **One shopping list for the home.** Write "3 milk" or "200 g feta" (or paste several lines via "Several at once") and everybody sees it at once. The rows are grouped by aisle; a tick moves a thing into the cart, "Shopping done" clears the cart, and both can be taken back. You can keep several lists and set the names and order of the aisles.
- **Plan the week.** Put a recipe or a free line ("leftovers") on a day, for lunch, dinner, breakfast or other. One cooking can cover several days. Move it or take it off, with Undo.
- **Buy for the week in one step.** "Missing onto the list" adds up what the week's dishes need, takes off what is at home where the units compare, and puts what you leave ticked on the list, with the dish it is for.
- **From a recipe to the list.** Tick the ingredients you are missing and put them on the list. A private recipe's name is shown to nobody else.
- **Know what is at home.** Food and everything else (soap, cleaning things, batteries), with quantity, place, best-before date and a least quantity. See it as a table or as cards by place, filter by place or by low, empty, running out and frozen, and take things out with two taps.
- **What is short stands on top of the list.** A thing below its least quantity is offered there; one press puts it on the list with the missing quantity. Nothing is added by itself.
- **From the cart to the cupboard.** "Shopping done" offers what you bought for the stock in one dialog; skipping it loses nothing. A recipe shows which ingredients are at home and which are missing.
- **Type a recipe once.** One ingredient per line ("200 g rice", "1 onion"), one step per line. Amount, unit and food are read from the line, and what you typed is kept.
- **Find it again.** Search by name or by ingredient, show only your favourites or what takes up to 30 or 60 minutes, and sort by name or time.
- **Cook from it.** Ingredients beside the steps on a computer, one below the other on a phone.
- **Share or keep to yourself.** A recipe is for the whole household, or private: then only you see it.
- **Change your mind.** Edit a recipe, or delete it and take it back: deleted recipes stay 30 days in the bin.
- **Invite your household.** People join by a link and sign in with a password and an authenticator app.

A shop mode, reminders of dates and use without a network are not there yet.

## Install

You need Docker with Compose. In the folder of this repository:

```bash
docker compose up -d --build
```

```bash
docker compose logs app
```

Open `http://localhost:8080`. At the first start the setup asks for the setup code from the log, then creates the first account
(password, authenticator app, recovery codes). There is nothing to configure in files: the settings live in the app.

For anything but this machine, put a reverse proxy with HTTPS in front and set its address in the app (Settings, Installation, trusted proxies).

**If nobody can sign in** (for example the hub took the administrator's role): create an empty file `emergency` in the data folder and restart the app, `docker compose exec app touch /data/emergency && docker compose restart app`. Read the emergency code in the log (`docker compose logs app`), open `/emergency` within 30 minutes and make a new administrator. The file is deleted at the start and the code works once.

**Update:** get the new version of the repository and run `docker compose up -d --build` again; the database is brought up to date at the start.

**Backup:** everything worth keeping is in two volumes, `db` (the database) and `data` (the server's key file). Back up both.

## More

- Working on Household: [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)
- What changed in each version: [CHANGELOG.md](CHANGELOG.md)
- The rules of the app family: [base/RULES.md](base/RULES.md)
