# Buyer website

The public Fosol Hat website for buyers, in **English** (`/`) and **Bangla** (`/bn`). The home page is a landing page: our purpose, what we do for farmers, businesses and families, how a week works, our promises, this week's ordering windows (cycles) with a countdown to the cut-off, and the list of produce with this week's prices. Buyers can log in with their phone number, order for this week on `/order` (until the cut-off), and see their latest orders on their account page. A prepaid buyer whose wallet doesn't cover the order at the cut-off sees it **waiting for payment**, with the amount to add and the deadline. Each order opens on `/orders?id=…`: where the delivery is (packed, on the way with the driver's phone, delivered), the accepted quantities and what they pay. A **standing order** (`/standing-order`) repeats an order every week. **Farm boxes** (`/farm-boxes`, open to everyone) show the ready-made weekly boxes with this week's contents; a buyer subscribes and gets the box filled in as their order each week. The **wallet** (`/wallet`, also shown on the account page) shows the balance and every payment and delivery charge, and lets buyers **add money with bKash or Nagad**; the providers send them back to `/wallet/top-up`. Buyers **on credit** also see their credit limit and what they can still order for, and their **weekly invoices** on `/invoices`, each printable or saved as PDF. **Report a problem** (`/complaints`) lets buyers complain about a delivered product within 24 hours, with a photo; credits go back to the wallet.

Stack: [Next.js 16](https://nextjs.org) (App Router, Cache Components), [next-intl](https://next-intl.dev) for the two languages, [Tailwind CSS 4](https://tailwindcss.com) for styling. API calls go through the typed client in [`packages/api-client`](../../packages/api-client/README.md).

The same rule as the rest of the repo: **a developer with about 2 years of experience must be able to read the code.**

> Next.js 16 differs from older versions (for example `middleware.ts` is now `proxy.ts`). The matching docs are in `node_modules/next/dist/docs/`; read them before using an API you don't know (see `AGENTS.md`).

## Run it

1. Start PostgreSQL and the API (see [docs/backend/README.md](../../docs/backend/README.md) section 1). The API must run on http://localhost:5080.
2. Once, in the repo root: `npm install`.
3. In the repo root: `npm run web`. Open http://localhost:3000 (English) or http://localhost:3000/bn (Bangla).
4. To log in the first time, tap **New here, or forgot your password?**, enter any Bangladeshi mobile number (e.g. `01788888888`) and choose a password. No SMS is sent in Development: the code is in the API console, `Login code for +8801788888888: 123456` Then log in with the number and password (the code is asked again only while OTP is switched on). The account page has **Change password**.

The API address comes from the `API_URL` environment variable (default `http://localhost:5080`). The browser never calls the API itself: only the Next.js server does (see "Login" below).

| Command (in `apps/web`) | What it does |
|---|---|
| `npm run dev` | Development server with instant reload |
| `npm run build` | Type-checks and builds for production |
| `npm run start` | Runs the production build on port 3000 |
| `npm run lint` | ESLint |

## Structure

```
messages/
├── en.json                 every English text, grouped by page or component
└── bn.json                 the same keys in Bangla
src/
├── proxy.ts                runs before each request: renews an expired login, picks the language
├── i18n/
│   ├── routing.ts          the languages: en (default, no prefix) and bn (/bn)
│   ├── navigation.ts       Link, redirect, usePathname that keep the language in the URL
│   └── request.ts          loads the texts of the current language; Bangladesh time zone
├── app/
│   ├── globals.css         the design system: every colour, shadow and corner size; fonts
│   └── [locale]/           every page, once per language
│       ├── layout.tsx      <html>, fonts, header and footer
│       ├── page.tsx        the landing page: puts the sections from components/home/ in order
│       ├── login/          phone + password (→ SMS code) → logged in; or set a password with an SMS code
│       ├── account/        the logged-in buyer's details, wallet balance, latest orders, "Log out"
│       ├── order/          this week's order: OrderForm (products + summary + delivery time), QuantityControl (Add, −, +)
│       ├── organization/   the buyer's business: OrganizationManager, OrganizationForm (set up / edit), StaffList (invite, cancel, remove, leave), InvitationList (join or decline)
│       ├── standing-order/ the order repeated every week: StandingOrderManager (pause, resume, delete)
│       ├── orders/         one order: delivery steps, ordered vs accepted quantities, total, or "waiting for payment" when
│       │                   on hold (?id= in the query, so the page shell stays static)
│       ├── wallet/         the buyer's wallet: balance (or what they owe), history, AddMoneyForm (bKash/Nagad);
│       │                   credit terms for buyers on credit; top-up/ is the return page after paying
│       ├── invoices/       weekly invoices for buyers on credit: status, totals, due date, lines;
│       │                   print/ is one invoice to print or save as PDF (PrintButton)
│       ├── complaints/     report a problem with a recent delivery (ReportProblemForm) and see the outcome
│       ├── produce/        every product with this week's price, grouped by category (the home page shows the first 8)
│       ├── not-found.tsx   404 page
│       └── [...rest]/      sends unknown addresses to the 404 page
├── components/             Header (+ NavLink, MobileMenu), Footer, Container, LanguageSwitch, Notice, icons
│   └── home/               one file per landing page section: Hero, Purpose, WhatWeDo, HowItWorks,
│                           StatsBand, CurrentCycles (live), Promises, ProduceList (live), CallToAction
├── orders/
│   └── actions.ts          server actions: setOrderLine, cancelOrder
├── standing-orders/
│   └── actions.ts          server actions: saveStandingOrderFromOrder, pauseStandingOrder, resumeStandingOrder, deleteStandingOrder
├── wallet/
│   └── actions.ts          server action: startTopUp (returns the bKash/Nagad page to go to)
├── complaints/
│   └── actions.ts          server action: createComplaint (sends the form and photo as multipart/form-data)
├── organizations/
│   ├── actions.ts          server actions: createOrganization, updateOrganization, inviteStaff, cancelInvitation, removeStaff, acceptInvitation, declineInvitation, leaveOrganization
│   └── load.ts             loadMyOrganization(token): found / none / logged out / team account; loadMyInvitations(token)
├── auth/
│   ├── actions.ts          server actions: startLogin, logIn, requestCode, setPassword, changePassword, logOut
│   ├── cookies.ts          the two login cookies and how they are saved
│   └── refresh.ts          renews tokens, at most once per refresh token
└── lib/
    ├── api.ts              the API client (server only) and bearer(token)
    ├── apiErrors.ts        getErrorCode: API error → key in messages "Errors"
    ├── digits.ts           toEnglishDigits: ০১৭… → 017…
    ├── dates.ts            parseDateOnly for "2026-12-15"-style dates
    └── money.ts            takaFormat: "৳60" / "৬০৳" for format.number
```

## Languages

- English is the default and has no prefix: `/`, `/login`. Bangla adds `/bn`: `/bn`, `/bn/login`. `/en/...` redirects to `/...`.
- Only the URL decides the language. The site doesn't guess from the browser and doesn't remember the last choice, so `/` is always English. The switch in the header goes to the same page in the other language.
- **Every visible text** lives in `messages/en.json` **and** `messages/bn.json` under the same key. Never write text directly in a component.
  - In a server component: `const t = await getTranslations("Home"); t("heroTitle")`.
  - In a client component (`"use client"`): `const t = useTranslations("Home");`.
- Numbers in Bangla texts: write `{count, number}`, not `{count}`, so they are shown in Bangla digits (৮ instead of 8).
- Names from the API come in both languages (`nameBn`, `nameEn`): pick with `locale === "bn" ? x.nameBn : x.nameEn`.
- Dates and times: use next-intl's `format.dateTime(...)` (`getFormatter()` on the server). It uses the page's language and Bangladesh time. For calendar days such as the harvest date, use `parseDateOnly(...)` with `timeZone: "UTC"`.
- API errors are shown with our own texts: the API's error code (`otp.expired`) is a key under `"Errors"` in both message files. Add a text there when the API gets a new error code buyers can hit.

## How a page gets its data

Next.js 16 with **Cache Components** builds as much of each page as it can ahead of time (texts, layout) and streams the rest in when someone visits. The rule:

- Parts that need data that changes (cycles, products) or the visitor's cookies sit in a `<Suspense fallback={...}>` box. Inside, the component calls `await connection()` (or reads `cookies()`) and then the API. See `components/home/CurrentCycles.tsx`.
- Everything else is static and needs nothing special.
- `next build` tells you if a part reads request data outside a `<Suspense>` box.

The cycles and produce list are loaded fresh on every visit, so changes in the admin app show up immediately.

**Prices** (`components/home/ProduceList.tsx`): the produce list asks for `/cycles/current`, takes the cycle with the earliest cut-off, and loads `/catalog?cycleId=…&market=Dhaka`. Only products on that cycle's **published** price list are shown, each with its buyer price (`৳60 / kg`, `৬০৳ / কেজি` in Bangla). Between cycles, or before the week's price list is published, every active product is shown without a price, with a short note. Visitors see **Dhaka** prices; a logged-in buyer sees their organization's market.

## Ordering

Orders belong to the buyer's **business or household** (organization). Before the first order, `/order` sends the buyer to `/organization` to set it up: type, name, phone for deliveries, address and area. There the owner also **invites staff** by phone number (Bangla digits are fine); the invited person logs in with their own number, sees the invitation on the same page and joins or declines. Staff see and change the same order and can leave. Only the owner edits the details, invites and removes staff.

`/order` (login needed) shows this week's products and prices for the organization's **market** (Dhaka, or village hub prices; ops decide in the admin app). Next to them (below on phones) is the organization's order.

- **Add** orders 1 unit. **−** and **+** change it by half a kilo, or by 1 piece or dozen. A typed amount is saved on Enter or when leaving the box. 0 takes the product out.
- Every change is saved straight away by a server action (`orders/actions.ts`), and the page shows the order exactly as the API returns it. While a change is being saved, all buttons are disabled. This avoids two changes racing each other.
- The order can change until the cut-off. After that the API refuses changes (`order.cutoff_passed`, shown from `messages`, `Errors`), and once the lock job has run the order is shown as final.
- **Cancel order** cancels the whole order. Adding a product afterwards starts a new, empty order.
- Payment is on delivery for now, and the page says so.
- Team accounts (Ops, Admin) can't order: the page says so instead of showing the products.

**Standing order.** "Repeat every week" in the order summary saves the order's products and quantities as the organization's standing order. When a new week opens, the API fills in that week's order from it, at that week's prices, and the summary says so; members can still change or cancel it. `/standing-order` (also linked from the account page) shows the list and has **Pause**, **Resume** and **Delete**. To change the list, change a week's order and press "Repeat every week" again.

**Farm boxes.** `/farm-boxes` (in the header, and linked from the account page) lists the boxes ops offer, with this week's contents once they are sent. Visitors are asked to log in; a buyer can **subscribe**, **switch** to another box, **pause**, **resume** or **cancel** (server actions in `farm-boxes/actions.ts`). When the week's box is sent, the API fills in the buyer's order from it at their market's prices, and the order summary says so; they can change it, or empty it to skip the week. An organization has a standing order or a farm box, not both: the page shows the API's message if they try.

## Login

1. `/login` asks for the mobile number (Bangla digits are fine) and password, then the SMS code while codes are switched on. **New here, or forgot your password?** sets a password with an SMS code, which is always required there (this also creates the account for a new number). On `/account`, **Change password** (`account/ChangePasswordForm.tsx`) asks for the current and a new password; other devices are logged out and the cookies get new tokens. The form calls the **server actions** in `auth/actions.ts`, which call the API.
2. On success the API's tokens are saved in two **httpOnly cookies** (`fh_access`, 15 minutes; `fh_refresh`, longer). JavaScript in the browser can't read them, so a malicious script can't steal the login.
3. When the access cookie has expired, `proxy.ts` uses the refresh cookie to get new tokens before the page renders. Each refresh token works only once, and the API logs the user out everywhere if one is reused, so `auth/refresh.ts` makes sure parallel requests with the same token share a single refresh. This relies on one website server process; with several, the refresh would need a shared store (for example Redis).
4. Pages that need the user (`account/page.tsx`) read the access cookie and call the API with `bearer(accessToken)`. No cookie means not logged in: redirect to `/login`.
5. "Log out" tells the API to forget the refresh token and deletes both cookies.

Any phone number can sign up by setting a password. New numbers become **Buyer** accounts.

## Design

- Mobile first: design for a 390 px wide phone, then add `sm:` / `lg:` classes for wider screens.
- **Every colour, shadow and corner size comes from the design system** in `src/app/globals.css` (`@theme`). Tailwind writes each variable to `:root` and makes a class for it: `--color-primary` → `bg-primary`, `--color-text-secondary` → `text-text-secondary`, `--radius-lg` → `rounded-lg`, `--shadow-sm` → `shadow-sm`. Tailwind's own colours (`green-600`, `stone-200`, `white`) are switched off, so a hex code or another palette in a component won't work, by design.
- Change `--color-primary` (with its `-hover`, `-light` and `-dark` shades) and the whole site takes the new identity.
- What each colour is for:

| Use | Classes |
|---|---|
| Page background | `bg-background` (set on `<html>`) |
| Cards, forms, content boxes | `bg-surface border border-border rounded-lg shadow-sm`; quiet boxes `bg-surface-secondary` |
| Main buttons and important actions | `bg-primary text-text-on-primary hover:bg-primary-hover` |
| Links in text | `text-primary` (green, dark enough on cream) |
| Header | A full-width white bar (`bg-surface`, `border-b border-border`) that stays at the top. Two-tone name (green + `text-accent-dark` gold) in the display font. Links `text-text-secondary`; the current page is bold with a small gold dot (`NavLink.tsx`). One gold pill button `bg-accent rounded-full` (Log in / My account). On phones the links and the button move into the ☰ menu (`MobileMenu.tsx`). |
| Supporting sections (the hero box) | `bg-secondary-light border-secondary` |
| Highlights and badges (countdown, product letters) | `bg-accent-light text-primary-dark`, `ring-accent`; gold text on cream: `text-accent-dark` |
| Highlighted words in big headings | `text-primary-bright` (the lighter green, e.g. "every week") |
| Full-width dark band (stats) | `bg-primary-dark`, numbers `font-display text-accent`, labels `text-secondary-light` |
| Headings / descriptions and labels | `text-text-primary` / `text-text-secondary` |
| Dividers and input borders | `border-border`, `border-border-light`; focus `focus:border-primary focus:ring-primary-light` |
| Errors | `text-danger bg-danger/10` (also `success`, `warning`, `info` for later) |

- `text-text-muted` is too light for real text: use it for placeholders only.
- Hover effects use `transition-colors duration-200` or `transition-shadow duration-200`.
- Icons: `<Icon name="leaf" />` from `components/icons.tsx` (simple line icons that take the text colour). Add a new one there as one SVG path.
- Header links to parts of the home page use ids on its sections (`/#purpose`, `/#how-it-works`, `/#this-week`); the Produce link goes to its own page, `/produce`, because the home page shows only the first 8 products; give a new section `scroll-mt-24` so its heading isn't hidden under the header.
- Fonts: body text DM Sans (Latin) + Noto Sans Bengali. Big headings use the class `font-display`: Playfair Display (Latin) + Noto Serif Bengali. Bangla pages get slightly bigger text and more line spacing.
- Page width: pages wrap their content in `<Container>` (`components/Container.tsx`, `max-w-6xl`). Something that should run the full screen width, like the stats band, simply stays outside it.
- The logo is a placeholder (ফ on a leaf shape in the accent colour, in `components/Header.tsx`) until the real one exists.

## Adding a page

1. Create `src/app/[locale]/<name>/page.tsx`. Start it with `const { locale } = await params; setRequestLocale(locale);` like the other pages.
2. Add its texts to **both** `messages/en.json` and `messages/bn.json`.
3. Link to it with `Link` from `@/i18n/navigation` (not `next/link`), so the language stays.
4. If it needs a new or changed endpoint, change the backend first, then regenerate the client (`npm run api-client:update` in the repo root, with the API running).
5. `npm run build` and `npm run lint` must pass. Check the page in both languages and on a phone-sized window.
