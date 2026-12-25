<h1 align="center">Khayaal Restaurant Cashier System</h1>

<p align="center"> 
  <a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/stargazers"><img src="https://img.shields.io/github/stars/mohamedsaeed138/Khayaal-Restaurant-Cashier-System" alt="Stars Badge"/></a>
<a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/network/members"><img src="https://img.shields.io/github/forks/mohamedsaeed138/Khayaal-Restaurant-Cashier-System" alt="Forks Badge"/></a>
<a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/network/members"><img src="https://img.shields.io/github/last-commit/mohamedsaeed138/Khayaal-Restaurant-Cashier-System" alt="Last Commit"/></a>
<a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/pulls"><img src="https://img.shields.io/github/issues-pr/mohamedsaeed138/Khayaal-Restaurant-Cashier-System" alt="Pull Requests Badge"/></a>
<a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/issues"><img src="https://img.shields.io/github/issues/mohamedsaeed138/Khayaal-Restaurant-Cashier-System" alt="Issues Badge"/></a>
<a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/graphs/contributors"><img alt="GitHub contributors" src="https://img.shields.io/github/contributors/mohamedsaeed138/Khayaal-Restaurant-Cashier-System?color=2b9348"></a>
<a href="https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/blob/master/LICENSE.txt"><img src="https://img.shields.io/github/license/mohamedsaeed138/Khayaal-Restaurant-Cashier-System?color=2b9348" alt="License Badge"/></a>
</p>

## Description

Khayaal is a cashier system for cafes and restaurants: selling, stock, recipes, purchases, table bookings and reports, in English and Arabic.

It began as a Windows desktop app for a college databases course. This version is a full rebuild as an installable web app that keeps the original look and screens. The original is still here, untouched, as [`v1.0.0`](https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System/tree/v1.0.0).

![Home](Screenshots/v2/home.png)

## Features

- **Till:** tap to order, cash or card with change due, 80 mm receipts. Bills are numbered 1, 2, 3 without gaps. Pressing Save twice, or retrying after a lost connection, never makes a second bill.
- **Stock:** every sale takes its recipe from stock. Two tills cannot sell the same last portion. Every movement is recorded.
- **Voids instead of deletes:** a bill is never erased. Voiding asks for a reason and whether the food was made, then returns the ingredients or records them as waste.
- **Manager approval:** a manager signs for one action on the cashier's screen, without the cashier signing out.
- **Purchases, recipes, bookings and best sales**, with paging, filters and Excel export.
- **Three roles**, enforced by the server:

  | | Owner | Manager | Cashier |
  |---|---|---|---|
  | Sell, print, bookings | Yes | Yes | Yes |
  | Bills | All | All | Their own |
  | Void a bill, sell without enough stock | Yes | Yes | With approval |
  | Menu, materials, recipes | Yes | Yes | View |
  | Purchases, stock corrections, reports, export | Yes | Yes | No |
  | Users, settings, audit, logs | Yes | No | No |

- **Audit and logs:** who changed what, with old and new values, linked to the server log.
- **Forgotten passwords:** people add and confirm their own email, then reset their password with a link that works once, for 2 hours. Without a mail server, an owner resets it.
- **English and Arabic**, with true right-to-left layout.
- **Dark, light or the system's theme**, remembered on each device.
- **Configurable currency** (Egyptian pound by default). Old bills keep the currency they were made in.
- **Installable (PWA):** opens without a connection and keeps the menu and the current order. Saving a bill needs the server.

## Technologies

- ASP.NET Core 11, EF Core 11, ASP.NET Core Identity, SQL Server
- Angular 22 with the Angular CDK
- FluentValidation, Serilog, ClosedXML, SkiaSharp, MailKit, xUnit, Vitest

## Run it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download), [Node.js 26](https://nodejs.org) and SQL Server LocalDB, which comes with Visual Studio. For another SQL Server, change the connection string in `backend/src/Khayaal.Api/appsettings.Development.json`.

```sh
git clone -b agentic-dev https://github.com/mohamedsaeed138/Khayaal-Restaurant-Cashier-System.git
cd Khayaal-Restaurant-Cashier-System/frontend
npm ci
npm run build
cd ../backend/src/Khayaal.Api
dotnet run
```

Open <http://localhost:5080>. The database and sample data, with photos, are created on the first start. Sample sign-ins, which exist in development only, are `owner`, `manager` and `cashier`, all with the password `Khayaal-Demo-1`.

No real email is sent in development. Each message is saved as an `.eml` file in `backend/src/Khayaal.Api/App_Data/emails`; open it to follow its link.

While changing the frontend, keep `npm start` running in `frontend`: it rebuilds on every save, and the API serves the result.

### Tests

```sh
cd backend && dotnet run --project tests/Khayaal.Tests   # uses temporary LocalDB databases
cd frontend && npm test
```

### Production

```sh
cd frontend && npm ci && npm run build
cd ../backend && dotnet publish src/Khayaal.Api -c Release -o ../publish
```

Serve it over HTTPS, which signing in and installing both need. Set these as environment variables, never in the source:

| Setting | Meaning |
|---|---|
| `ConnectionStrings__Khayaal` | The SQL Server database |
| `Owner__UserName`, `Owner__Password`, `Owner__FullName` | The first owner, created only while there is none. The password must be changed at first sign-in, then remove these settings. |
| `Owner__Email` | Optional. Lets the first owner reset a forgotten password |
| `FileStorage__RootPath` | Folder for menu photos and signing keys, such as `D:\Khayaal\Data`. Keep it outside the published app, so a new version never touches it |
| `Mail__Host`, `Mail__Port`, `Mail__User`, `Mail__Password` | The SMTP server, always over an encrypted connection. Leave the host empty to turn email off |
| `Mail__FromAddress`, `Mail__SiteAddress` | The sender, and the address people open the app at, which goes into the links |

**Back up both the database and the storage folder.** Menu photos are files there, not in the database. The `keys` folder protects sign-ins, so keep its copies private.

## How it is built

```
backend/src/Khayaal.Domain          entities and rules, no dependencies
backend/src/Khayaal.Application     use cases, validation, permissions, paging
backend/src/Khayaal.Infrastructure  database, sign-in, audit, Excel, photos, email
backend/src/Khayaal.Api             HTTP endpoints
backend/tests                       unit tests, and API tests on a real SQL Server
frontend/src/app                    core, shared ui, shell, and one file or folder per screen
```

The database is described in [docs/database.dbml](docs/database.dbml). Paste it into [dbdiagram.io](https://dbdiagram.io) to see the diagram.

## Screenshots

The food photos come from Wikimedia Commons: [authors and licences](backend/src/Khayaal.Api/SamplePhotos/CREDITS.md).

| | |
|---|---|
| ![Arabic](Screenshots/v2/home-arabic.png) | ![Receipt](Screenshots/v2/receipt.png) |
| ![Bookings](Screenshots/v2/booking.png) | ![Bills](Screenshots/v2/bills.png) |
| ![Raw materials](Screenshots/v2/raw.png) | ![Best sales](Screenshots/v2/best-sales.png) |
| ![Audit](Screenshots/v2/audit.png) | ![Login](Screenshots/v2/login.png) |
| ![Light theme](Screenshots/v2/home-light.png) | ![Account](Screenshots/v2/account.png) |
| ![Credits](Screenshots/v2/credits.png) | <img src="Screenshots/v2/phone.png" alt="On a phone" width="260"> |

<details>
<summary>The original desktop app (v1.0.0)</summary>

- Login Form ![Login Form](Screenshots/login.png?raw=true)
- Create new item ![Create new item](Screenshots/new%20item.png?raw=true)
- Home Form ![Home Form](Screenshots/home.png?raw=true)
- Best sales Form ![Best sales Form](Screenshots/best%20sales.png?raw=true)
- Bills Form ![Bills Form](Screenshots/bills.png?raw=true)
- Raw materials Form ![Raw materials Form](Screenshots/raw%20materials.png?raw=true)
- Relations Form ![Relations Form](Screenshots/relations.png?raw=true)
- Purchases Form ![Purchases Form](Screenshots/purchases.png?raw=true)
- Create new booking ![Create new booking](Screenshots/new%20booking.png?raw=true)

</details>

## Contribution Guidelines

We welcome contributions to improve the Khayaal Restaurant Cashier System! If you'd like to contribute, please follow these guidelines:

1. Fork the repository and clone it to your local machine.
2. Create a new branch for your feature or bug fix: `git checkout -b feature/new-feature` or `git checkout -b bugfix/issue-number`.
3. Make your changes and test thoroughly.
4. Commit your changes with descriptive commit messages: `git commit -m "Add new feature"` or `git commit -m "Fix issue #123"`.
5. Push your changes to your fork: `git push origin feature/new-feature`.
6. Submit a pull request to the `master` branch of the original repository.
7. Ensure your pull request description clearly explains your changes and the problem it solves.

We appreciate your contributions and thank you for helping to improve Khayaal Restaurant Cashier System!

## License

This project is licensed under the MIT License. See the [LICENSE](LICENSE.txt) file for details.

## Authors/Contributors

- [Mohamed Saeed](https://github.com/mohamedsaeed138)
- [Khalid Saied](https://github.com/Khalidsaied)
- [Hossam Waleed](https://github.com/GreenVenom77)
- [Ahmed Gharieb](https://github.com/MeloR1)
- [Aml Rashwan](https://github.com/amlrashwan20)
