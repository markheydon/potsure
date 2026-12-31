# Potsure product specification

**Document type:** Reference  
**Audience:** Maintainers, contributors, and coding agents  
**Source:** Transcribed from the approved problem statement and product specification, Version 1.0 (02 Nov 2026). The Word file is not kept in git. This Markdown file is the product reference for Spec Kit `/specify` and later slices.

Potsure is a lazy-friendly budgeting app that turns bank statements into a working 50/30/20 pot plan.

How to read this document: Sections 1-8 explain the problem, proposed solution, intended users, benefits and key decisions. Sections 9-12 contain the detailed requirements, data model and security controls. Appendix A is the historical constitution seed (superseded for engineering gates by [.specify/memory/constitution.md](../.specify/memory/constitution.md) v1.0.0). Appendix B records product outcomes that add acceptance detail. Durable engineering constraints from the original plan and standards appendices are summarised at the end; Azure SKUs, AppHost APIs and SQL topology are omitted and are chosen per slice in `/speckit-plan` (see [docs/deployment-storage.md](deployment-storage.md) for current application persistence).

---

## Part One - Stakeholder overview

### 1. Executive summary

Potsure is a proposed budgeting app that helps people turn bank statements into a practical plan for their money. It uses the popular 50/30/20 rule as the default split: 50% for Needs, 30% for Wants and 20% for Savings & Debt. Users can also choose a common alternative of 75/15/10. The idea builds on the pots approach described in Monzo's The Book of Money: set money aside in named buckets so everyday spending and future commitments have a clear place in the budget.

The core idea of the proposed app is deliberately for "lazy" budgeters: people who believe in the method but will not open a spreadsheet regularly. A user should be able to upload one or more Monzo-format CSV statement files from a single Monzo bank account, review the recurring income and expense patterns detected by the app, and assign expenses to Needs, Wants or Savings & Debt. V1 supports only Monzo-format CSV imports and one bank account per user. Users can optionally associate expenses with bank pots, each mapped to one of those categories.

Potsure will compare recorded funding and actual outgoings against the selected budget ratio and will support a short review whenever the user needs one: after income arrives, before upcoming costs or when fresh statements are uploaded. Users will be able to update the plan and separate money in their bank without having a single fixed payday. Statement imports reduce manual upkeep; they do not move money or establish live bank-pot balances.

Potsure is the working title and may change later.

**At a glance**

| Item | Statement |
|------|-----------|
| What it is | A budgeting app that turns uploaded bank statements into a maintained pot plan, using either the 50/30/20 rule or 75/15/10 as an alternative. |
| Who it is for | Monzo users who want the pots method without the weekly spreadsheet upkeep. Other-bank users are a possible future audience, not supported in v1. |
| Two equal jobs | (1) discover and categorise recurring transactions; and (2) track actual spending against the budget allocation. |
| Non-negotiable | Users' financial information must be protected, whether they run the app themselves or use an instance operated for them. |

### 2. Problem statement

The 50/30/20 budgeting rule works. A spreadsheet that implements it works too but only for a person disciplined enough to open it at least weekly and keep income, expenses and pot balances up to date. Most people who adopt a pots-based budget abandon the maintenance long before they abandon the intent, and the spreadsheet quickly drifts out of date.

The result is a gap between a sound financial strategy and the day-to-day behaviour needed to run it. A spreadsheet is also manual end-to-end: every recurring bill, every irregular "ad-hoc" purchase and every pot top-up must be typed in and reconciled by hand. There is no automated way to look at what happened in the bank account and ask "did my pots cover it, and does my budget still balance?".

In summary: People who believe in the 50/30/20 budgeting method need a tool that keeps the plan current from their bank statements with almost no ongoing effort, instead of a spreadsheet that only rewards the already disciplined.

**Pain points the app must remove**

- **Manual upkeep:** a plan only stays accurate if the user edits it weekly; most will not.
- **No transaction awareness:** a spreadsheet does not know what left the bank account, so it cannot tell you if a pot ran short.
- **Irregular spending is invisible:** one-off ("ad-hoc") spending on groceries, household items or tech can only be guessed rather than derived from real spend. These expense types still belong to one of the three budget categories.
- **Shortfall is discovered too late:** you only see you under-funded a pot after the money has gone.
- **No balance check:** nothing confirms whether total income and total outgoings truly fit the 50/30/20 (or 75/15/10) ratio.

### 3. Background and context

#### 3.1 The budgeting model (50/30/20 and 75/15/10)

The app will be built around percentage-based budgeting, where after-tax income is split into a few fixed proportions rather than tracked line by line. The primary/default 50/30/20 rule allocates 50% to needs, 30% to wants and 20% to savings. The alternative 75/15/10 model shifts more room to essentials which can be a better fit for lower incomes where a 50% needs budget is unrealistic.

The primary model is 50/30/20: 50% Needs, 30% Wants and 20% Savings & Debt. The alternative is 75/15/10: 75% Needs, 15% Wants and 10% Savings & Debt.

| Budget category | 50/30/20 (primary/default) | 75/15/10 (alternative) | Covers |
|-----------------|----------------------------|------------------------|--------|
| Needs | 50% | 75% | Rent, council tax, utilities, insurance, essential bills. |
| Wants | 30% | 15% | Subscriptions, eating out, hobbies, discretionary spend. |
| Savings & Debt | 20% | 10% | Pension, savings, debt repayment, emergency reserve. |

The app must support exactly two selectable presets: 50/30/20 as the primary/default and 75/15/10 as the alternative. No other or custom models are in scope.

#### 3.2 Budgeting workflow and outputs

The budgeting workflow brings together income sources, planned expenses, recorded funding and imported transactions. Income may come from one or more sources on regular or irregular schedules. The app balances the budget at three fixed category levels: Needs, Wants and Savings & Debt. These categories are the basis of the budget, regardless of how the user organises money into pots in their bank.

Users might have three bank pots named Needs, Wants and Savings & Debt, or use pots such as Bills, Taxes, Gifts and Subscriptions to organise their money in more detail. These are all pots in Monzo terms: the Monzo app does not support a hierarchy of bank pots. Each Monzo pot used in the budget is mapped to exactly one of the three budget categories.

The selected preset sets target proportions for Needs, Wants and Savings & Debt. For example, Bills and Taxes pots may map to Needs, while Gifts and Subscriptions pots may map to Wants. Using more pots does not create additional budget categories or ratios.

The key outputs compare planned and actual amounts at the three budget-category levels, showing under- or over-funding, required income and any overall income shortfall. Reports identify which category is driving a ratio-related shortfall. Amounts from all pots mapped to a category are combined with any activity assigned directly to that category, counting each amount once only. Actual activity comes from uploaded statements and is combined with user-confirmed planning inputs; expected income remains separate from money already received.

**Core budgeting concepts**

- Needs, Wants and Savings & Debt are the three fixed budget categories. Bank pots are optional ways to organise money; each pot used in the budget maps to exactly one category.
- Recurring expenses may have fixed amounts or variable amounts and irregular purchase dates, such as groceries. Estimate confirmed recurring variable spending from the last three months' average monthly total, or available history if shorter. Genuine one-off spending is shown only as actual activity after it occurs, never as a guessed forecast.
- Payment type provides useful context, such as Direct Debit, Standing Order or Debit Card.
- Headline outputs assess the budget at the three category levels: planned versus actual activity, funding gaps, required income and the category driving a ratio-related shortfall. Pot mappings support these category totals; they do not introduce separate budget ratios. No external workbook is required to understand the workflow.

### 4. Goals and success criteria

Potsure has two primary goals of equal weight:

1. Discover and categorise recurring transactions from statements; and
2. Track actual spending against the chosen budget allocation.

Neither is secondary to the other.

| ID | Goal | Success looks like |
|----|------|-------------------|
| G1 | Remove weekly manual upkeep | A user can go weeks without touching the app, upload fresh statements, and get an accurate plan in minutes. |
| G2 | Discover recurring income and expenses | The app suggests recurring income and payments from uploaded statements; users confirm rather than type them in. |
| G3 | Track actual vs budgeted by category | Each budget category shows planned, actual and under/over at a glance, retaining the spreadsheet's plan-versus-actual comparison. Optional bank-pot detail shows how the category total is made up. |
| G4 | Surface shortfalls early | The app flags budget categories projected to run short, shows the overall income shortfall and identifies the limiting budget category. Bank-pot detail highlights contributing funding gaps where pots are configured. |
| G5 | Confirm the budget balances | A clear yes/no on whether income and outgoings fit the selected 50/30/20 or 75/15/10 ratio. |
| G6 | Be safe to run independently | Financial information is protected and access is restricted, including when an instance is available over the internet. |

**Different schedules, the same useful check:** Someone paid weekly and someone receiving irregular self-employed income can review a chosen budget period without setting a fixed payday. The default look-ahead is three months. Users may start with one month of statements, identify recurring payments themselves and add history a month at a time; explain that at least three months improves automatic suggestions. Annual payments may need several years of history or manual identification.

**Users can revisit reports daily:** The same inputs must give the same totals, and uploading overlapping statements must not count transactions twice. Expected income must be clearly distinguished from money already received. The app must not imply that costs are covered when funding or payment dates are uncertain.

### 5. Target users and personas

**Primary: the lazy believer**

Convinced by the pots method and already using named Monzo pots but will not maintain a weekly spreadsheet. May leave budgeting until the last minute, hurriedly upload a couple of months of statements and want to know whether the current month is covered. Values low effort over fine-grained control. Income may be monthly, weekly, from several sources or ad-hoc, including self-employment; no fixed payday is required.

Low-effort, occasional budgeters remain the primary audience. The same workflows also support users who review their finances frequently, including daily. Users can revisit their plan and reports whenever they choose and upload new statements as often as needed.

No mandatory review frequency, waiting period or single-payday workflow is imposed. Frequent use does not provide live bank data; report freshness remains limited by the latest uploaded statements and confirmed inputs.

**Future audience: the non-Monzo pots budgeter**

Uses the same percentage method at another bank and wants the same plan-versus-actual view and shortfall warnings, with or without native pots. Support for other banks' statement formats and more complex multi-account situations may be considered after v1. V1 accepts only Monzo-format CSV files from one Monzo account per user.

### 6. Scope

**In scope**

- Manual upload of one or more Monzo-format CSV statement files from a single Monzo bank account per user. Multiple files may cover different or overlapping periods for that same account. Generic CSV files and other banks' CSV layouts are not supported in v1.
- Automatic detection of recurring income and recurring expenses from uploaded transactions.
- User assignment of expense patterns and one-off transactions to one mandatory budget category and, optionally, a bank pot mapped to that category; confirmation of income sources and allocation splits.
- Two selectable budget presets: 50/30/20 (primary/default) and 75/15/10 (alternative).
- Funding input: users record amounts already set aside separately from planned future funding, directly against a budget category or against a bank pot mapped to it. Each amount is counted once in the category total.
- Shortfall calculation at the three budget-category levels, with optional bank-pot funding detail, plus overall required-income and limiting-budget-category outputs.
- Balance reporting: does income vs outgoings fit the chosen ratio.
- An app users can run themselves, with publicly available source code under an open-source licence.

**Out of scope (for the first version)**

- Automatic connections to banks or live transaction feeds. The first version uses uploaded statements only.
- Other banks' statement formats, non-CSV imports and multiple bank accounts per user, whether with one provider or across several financial organisations. These and more complex consolidated budgeting are possible future extensions, not v1 features. Bank pots mapped within the supported Monzo account do not count as additional accounts.
- Budget models other than 50/30/20 and 75/15/10, including custom user-defined ratios.
- Multi-currency budgeting (GBP assumed for v1).
- Investment tracking, tax calculations or financial advice.
- Separate mobile apps. The first version is a website designed to work on phones, tablets and computers.

### 7. Reporting and insights

Reporting is a first-class feature, not an afterthought. The following outputs are the minimum the app presents each time new statements are processed:

| Report | What it answers |
|--------|-----------------|
| Category health | For each budget category: planned, actual and under/over. Is the category funded enough? Optional bank-pot detail explains its funding and activity. |
| Income shortfall | Required income for each budget category under the selected ratio, compared separately with budgeted income and actual receipts. How much more income is needed? |
| Limiting factor | Which budget category is driving the ratio-related shortfall (for example Needs), with detail for its mapped bank pots where configured. |
| Budget balance | Does total income vs outgoings fit the chosen 50/30/20 or 75/15/10 ratio? (yes/no + gap). |
| Shortfall alerts | Which budget categories may run short within the selected budget period or chosen look-ahead period, whether or not the next payday is known, with optional bank-pot funding detail. |
| Recurring summary | All confirmed recurring income sources and expenses, with expense budget-category assignments, optional mapped bank pots and income allocation splits shown separately. |

### 8. Assumptions, risks and open questions

**Assumptions**

- V1 uses Monzo-format CSV statement exports. Validate the accepted column layout, field availability and parsing rules against real Monzo CSV files before implementation; do not assume other banks' CSV layouts are compatible.
- Users operate in GBP for v1.
- Users are willing to confirm detected patterns, even if they will not enter data from scratch.

**Risks**

| Risk | Impact | Mitigation |
|------|--------|------------|
| Unsupported or changed statement-file layouts | Transactions may not import correctly or may be placed in the wrong category | Test against real Monzo CSV exports, validate the expected layout and clearly reject unsupported formats or layouts without silently losing transactions. |
| Recurring payments are not recognised reliably | Users distrust suggestions | Let users confirm suggestions and correct mistakes; remember those corrections. |
| Protecting financial information in a publicly available app | Trust and legal exposure | Make privacy and security mandatory, support passkey sign-in, use safe defaults and keep only necessary data. Detailed safeguards are in Section 12 and Appendix A. |
| Expanding the first version to include automatic bank connections | Delays the first version | Keep the first version focused on uploaded statements. |

**Decisions on forecasting, history, spending and local mode**

- **Default forecast horizon:** three months, with users able to choose another period. Expected or estimated irregular income remains user-confirmed and separate from actual receipts; a three-month horizon does not guarantee that future income or costs are known.
- **One-off and recurring variable spending:** genuine one-off spending is shown only after it occurs and only as actual activity; the app must not guess future one-offs. Recurring spending can be fixed or variable, including irregular purchases such as groceries. Estimate recurring variable spending using the average monthly total for the last three months, or the available history when less than three months has been uploaded. Keep these estimates separate from actual spending and allow user confirmation or correction.
- **Statement history:** three months is the minimum history for normal automatic recurring-payment detection and the recommended starting upload, not an import or onboarding requirement. Users may upload just one month at a time; on first use with only one month, users identify and confirm recurring payments themselves. Explain that uploading at least three months will improve suggestions. Annual payments may not be reliably detected from a short history, so users may upload several years or identify them manually. Even three months does not guarantee that all recurring payments have been found.
- **Local single-user mode:** include account-free local mode in v1 (FR-27). It must remain local-only and must not expose unauthenticated access over a network. Every hosted or internet-accessible instance requires authentication and passkey support, whether serving one user, multiple users or multiple tenants.

---

## Part Two - Detailed specification

### 9. Functional requirements

Requirements are grouped by capability. "Must" items are required for a usable v1; "Should" items are strongly desired; "Could" items are candidates for later.

Implementation context: V1 accepts only Monzo-format CSV statement files from a single Monzo account per user. Use a maintained CSV parsing library and an explicit Monzo column mapping validated against real exports. Handle quoted fields, delimiters, encoding, dates and monetary values deliberately; validate required columns and report unsupported layouts and row errors clearly. Retain user confirmation of detected patterns and learn from corrections.

#### 9.1 Statement ingestion

| ID | Requirement | Priority |
|----|-------------|----------|
| FR-1 | Upload one or more Monzo-format CSV statement files from the same single Monzo account in a session. Validate the accepted Monzo layout and preserve the account association across later uploads. Reject unsupported formats and other banks' CSV layouts clearly; multiple statement periods do not imply multiple accounts. Accept a single month on first use and subsequent uploads a month at a time; also allow several months or several years in one session. Do not block onboarding because less than three months is available. | Must |
| FR-2 | Map Monzo CSV columns to transaction date, amount, currency, payment type, payee/name, description or notes, and source transaction ID where available. Confirm exact headers and field meanings against real Monzo exports; retain missing optional values explicitly rather than inventing them. | Must |
| FR-3 | De-duplicate overlapping transactions across statements (same transaction in two files). | Must |
| FR-4 | Possible future support for several accounts with Monzo or other financial providers, including other banks' statement layouts and consolidated budgeting. This is not a v1 capability; v1 import validation is required by FR-1. | Out of scope for v1 |
| FR-5 | Report parse errors clearly and never silently drop transactions. | Must |

#### 9.2 Pattern detection and categorisation

| ID | Requirement | Priority |
|----|-------------|----------|
| FR-6 | Detect recurring income where evidence supports it, including weekly, fortnightly and monthly credits from one or more sources. Allow users to record or confirm variable and ad-hoc income without forcing it into a recurring pattern. | Must |
| FR-7 | Detect recurring expenses, including fixed payments such as Direct Debits, Standing Orders and subscriptions, and recurring variable spending such as groceries even when purchase dates and amounts are irregular. Normal automatic detection requires at least three months of statement history. With less history, support user identification and confirmation instead of claiming reliable automatic detection. Annual payments may require several years or manual identification; do not claim a complete recurring-payment list from a short history. | Must |
| FR-8 | Infer cadence (Weekly / Fortnightly / Monthly / Yearly / Ad-hoc) where supported by history, distinguishing recurrence from whether dates or amounts are fixed. Confirmed recurring variable expenses use the average monthly total over the last three months, or the available history if less than three months exists. Label the history used and any coverage gaps; permit user corrections. Genuine one-offs have no forecast estimate. | Must |
| FR-9 | Let the user confirm, merge, split or reject each proposed pattern. | Must |
| FR-10 | Assign each expense pattern to one mandatory budget category (Needs / Wants / Savings & Debt) and, optionally, a bank pot mapped to that category and a tag. Income patterns define income sources and allocation splits, rather than being treated as expenses. | Must |
| FR-11 | Remember confirmed assignments and user corrections so re-uploads auto-categorise known payees consistently. | Must |
| FR-12 | Allow genuine one-off spend to be assigned to a budget category and, optionally, a mapped bank pot. Show it only once it has occurred and only as actual activity; never guess future one-offs. Keep uncategorised transactions visible for review. Recurring variable spending, such as groceries, is separate and may be estimated under FR-8 after user confirmation. | Should |

#### 9.3 Budgeting and pots

| ID | Requirement | Priority |
|----|-------------|----------|
| FR-13 | Select exactly one preset: 50/30/20 is primary/default; 75/15/10 is the alternative. Its target percentages apply only to the three fixed budget categories: Needs, Wants and Savings & Debt. Bank pots are optional; each pot used in the budget maps to exactly one category. No bank-pot hierarchy or custom category ratios are required or supported. | Must |
| FR-14 | Compute each budget-category allocation from total budgeted income for the selected period multiplied by its preset percentage. Users may allocate amounts to bank pots mapped to that category; these amounts plus any allocation not assigned to a bank pot must not exceed the category budget. Bank pots have no independent preset percentages. | Must |
| FR-15 | Record funding already set aside separately from planned future funding, directly against a budget category or against a bank pot mapped to it. Category totals combine funding in mapped pots with funding recorded directly against the category, counting each amount once only; no live bank-pot balance is implied. | Must |
| FR-16 | Show budget allocation, recorded funding, actual activity and under/over separately for each budget category, with optional detail for mapped bank pots. Combine activity assigned directly to the category with activity assigned through its mapped pots, counting each amount once only; retain the spreadsheet's plan-versus-actual comparison. | Must |
| FR-17 | Calculate required income for each budget category using its preset percentage and planned commitments for the same period; show the overall requirement and shortfall against budgeted income, with actual receipts shown separately. Mapped bank-pot commitments contribute to category totals once only. Bank-pot funding gaps provide detail; they do not create independent preset percentages or required-income calculations. | Must |
| FR-18 | Identify the limiting budget category driving a ratio-related income shortfall, with contributing mapped bank pots shown where configured. | Must |

Budget periods are independent of income arrival dates. Users can assess the current calendar month or another explicitly selected date range without a single pay-cycle boundary. Planned income and commitments must use the same period; weekly receipts are included by their expected dates within that period, not assumed to occur exactly four times per month. Actual income received is shown separately from user-confirmed expected or estimated income. For ad-hoc schedules, users can plan with a confirmed period income estimate and known receipts without inventing a next payday. Reports disclose coverage gaps in uploaded history and qualify projections when income timing or amounts are uncertain.

#### 9.4 Reporting and alerts

**Recurring summary (Must):** Display all user-confirmed recurring income sources and expenses, their cadence and typical or variable amounts, expense budget-category assignments, optional mapped bank pots and income allocation splits. Keep unconfirmed suggestions distinct from the confirmed plan.

| ID | Requirement | Priority |
|----|-------------|----------|
| FR-19 | State whether income and planned outgoings for the selected period fit the chosen ratio, with a yes/no conclusion and monetary gap. Distinguish this planning assessment from actual receipts and spending and qualify it when inputs are incomplete. | Must |
| FR-20 | Warn when a budget category is projected to run short within the selected budget period or forecast horizon. Default the look-ahead to three months, with user override. Include confirmed fixed commitments and estimates of confirmed recurring variable spending under FR-8, but no guessed one-offs. Provide mapped bank-pot funding-gap detail where configured. Use next-income dates only when known; expected funding is not money already available. | Must |
| FR-21 | Show a breakdown of the transactions driving actual spend for each budget category, with optional mapped bank-pot detail. | Should |
| FR-22 | Trend view across uploaded periods (for example month-on-month budget-category actuals, with optional bank-pot detail). | Could |
| FR-23 | Export the current plan in a portable format (for example CSV), including the three budget categories and any configured bank pots and their category mappings; this is mandatory alongside the personal-data export in FR-26. | Must |

#### 9.5 Accounts and data

| ID | Requirement | Priority |
|----|-------------|----------|
| FR-24 | Require user accounts and authentication for every hosted or internet-accessible instance, whether single-user, multi-user or multi-tenant. Passkey registration and sign-in are mandatory v1 capabilities. Only the local-only single-user mode in FR-27 may operate without accounts. | Must |
| FR-25 | Each user's data isolated from every other user. | Must |
| FR-26 | Provide permanent delete-my-data and export-my-data controls. The export includes the current plan and stored transaction data; users need no separate optional feature to obtain their plan. | Must |
| FR-27 | Provide account-free local single-user mode in v1. Restrict it to local-only access; it must not expose unauthenticated access over a network. Hosted and internet-accessible instances always require authentication and passkey support, including single-user, multi-user and multi-tenant deployments. | Must |

### 10. Data model

Every BudgetProfile has exactly three fixed budget categories: Needs, Wants and Savings & Debt. These cannot be removed or replaced; the selected preset sets their target percentages. Bank pots are optional ways to organise money, not additional budget categories. A user may have three bank pots named after the categories, or several pots such as Bills and Taxes mapped to Needs and Gifts, Subscriptions and Nights out mapped to Wants. Each bank pot used in the budget maps to exactly one category; pots have no parent-pot relationship or independent preset percentage. Category totals combine amounts from mapped pots with activity assigned directly to the category, counting each amount once only. Bank-pot setup is not required. V1 statement ingestion supports only Monzo-format CSV exports from one Monzo account. Other banks are a possible future extension.

The conceptual model below reflects the budgeting workflow and Monzo CSV transaction inputs. V1 associates each user's active BudgetProfile and imported statements with one Monzo account. Retain the account identity to validate uploads and de-duplicate transactions, not to consolidate multiple accounts. If CSV metadata does not establish account identity reliably, require explicit user confirmation rather than assuming a match. Persistence design is chosen in a later implementation plan after the constitution is regenerated.

| Entity | Key fields | Notes |
|--------|------------|-------|
| BudgetProfile | preset (50/30/20 or 75/15/10), budgeted income, currency, single Monzo bank-account reference | One active profile per user, associated with one bank account in v1; owns the three fixed budget categories, selected preset and optional bank-pot mappings for that account. |
| BudgetCategory | category (Needs/Wants/Savings & Debt), preset target %, budget allocation, planned funding, recorded funding | Exactly three per profile. Aggregates direct category amounts and amounts in mapped bank pots once only; ratios and required income are assessed here. |
| BankPot | name, budget-category ID (Needs/Wants/Savings & Debt), allocated amount, planned funding, recorded funding, optional external bank/account reference | Optional representation of a bank pot. Each pot maps to exactly one budget category; no parent-pot ID, nested pots or independent preset percentage. |
| IncomeSource | source, amount or variable-income estimate, cadence (including ad-hoc), optional expected receipt dates, budget-category allocation split | Detected from recurring credits where possible; user-confirmed variable or ad-hoc income is also supported. Expected receipts are not guaranteed income. |
| RecurringExpense | vendor, budget category, optional mapped bank pot, cadence, payment type, fixed/variable spending kind, fixed amount or average monthly estimate, history window and coverage, tag | Confirmed fixed or variable recurring expense, detected from sufficient history or identified by the user. Variable estimates follow FR-8; true one-offs remain actual transactions only. |
| Transaction | date, amount, currency, type, name, description, memo, account, source transaction ID where provided | Parsed Monzo CSV transactions; source of detection and actual activity, de-duplicated across uploads. |
| Assignment | transaction/expense pattern to budget category + optional mapped bank pot + tag | User-confirmed; reused on re-upload. Any selected bank pot must map to the assigned budget category. |
| PeriodSummary | period start/end, budgeted income, actual receipts, expected income, allocations, funding, actual activity, under/over, shortfall, limiting budget category, coverage/uncertainty | Computed at the three budget-category levels and overall, with optional mapped bank-pot detail. Each amount contributes to its category total once only. |

**Monzo CSV fields consumed**

Define the accepted Monzo CSV schema using real exports, documenting exact headers, required and optional columns and their meaning. Map available values to the conceptual fields below; do not assume a generic CSV schema or fabricate fields absent from the export:

- Posting/transaction date and transaction type (debit/credit, Direct Debit, and similar).
- Amount and currency.
- Payee / name and description / memo (used to match recurring vendors and tags).
- Account identity where available in the export, supplemented by user-confirmed association with the single Monzo account when necessary. Do not assume that every CSV row contains an account identifier. No multi-account merging or consolidation in v1.
- Unique transaction ID where provided (used for de-duplication across files).

### 11. Non-functional requirements

| ID | Attribute | Requirement |
|----|-----------|-------------|
| NFR-1 | Security | Financial data encrypted at rest and in transit; all inputs validated; see Section 12 and Appendix A. |
| NFR-2 | Privacy | Minimal data collection; clear retention and deletion; no third-party data sharing. |
| NFR-3 | Usability | A new user can go from upload to an initial plan in under 10 minutes for a straightforward setup, including confirmations and required budget and funding inputs. Bank-pot setup is optional and is not a prerequisite. |
| NFR-4 | Portability | Users can export their plan and raw data; no lock-in. |
| NFR-5 | Self-hostability | One-command (for example container) deployment; sensible defaults; documented setup. |
| NFR-6 | Openness | Public GitHub repo under a recognised OSS licence; contribution guide. |
| NFR-7 | Reliability | Parsing never silently loses transactions; imported totals reconcile to source totals with duplicates explicitly accounted for. |
| NFR-8 | Accessibility | Responsive, keyboard-navigable, WCAG-aware UI. |
| NFR-9 | Maintainability | Code follows the constitution (Appendix A) and engineering standards: documented, tested, DI, async, nullable, records, typed HTTP clients. |

### 12. Security and privacy

Because a public, hosted instance is explicitly in scope, security of stored financial information is a hard requirement rather than a nice-to-have. The intended constitution (Appendix A) makes "security-first" and "validate all inputs" binding principles. The following apply to any hosted build:

- Validate and sanitise every user input, including all uploaded statements and form fields. Treat all input as untrusted.
- Encrypt sensitive financial data at rest and enforce TLS in transit.
- Require authentication and passkey registration and sign-in for every hosted or internet-accessible instance, including single-user, multi-user and multi-tenant deployments. Enforce per-user and, where applicable, per-tenant isolation with server-side authorisation checks. Account-free local single-user mode is required in v1 under FR-27 and must remain local-only, with no unauthenticated network access.
- Store only what is needed; allow users to export and permanently delete their data.
- Never log raw statement contents or account numbers; redact in error reports.
- Secrets and keys held outside the repository; no credentials in source control.
- Dependencies scanned and kept current; a documented process for reporting vulnerabilities.
- Self-host mode should be safe by default (secure config out of the box).

**Design stance:** Treat every uploaded statement as highly sensitive personal financial data. When in doubt, store less, encrypt more, and make deletion easy and complete.

---

## Appendix A - Intended constitution seed

This appendix is the original Spec Kit `/constitution` prompt. It is historical input only. Engineering governance is [.specify/memory/constitution.md](../.specify/memory/constitution.md) (v1.0.0). Amend that file via `/speckit-constitution` when non-negotiable mandates change.

Establish the project constitution for Potsure: the non-negotiable principles that every later phase (specify, plan, tasks, implement) must obey. Generate a set of clearly named, numbered, testable principles, each with a short rationale, focused on code quality, testing and maintainability, plus the security and documentation mandates below.

**Non-negotiable mandates**

- Budget model policy: exactly three fixed budget categories, Needs / Wants / Savings & Debt. Only 50/30/20 (default) and 75/15/10 (alternative) are allowed. Bank pots are optional, have no hierarchy, and each pot used in the budget maps to exactly one category. Combine mapped-pot amounts with direct category amounts without double-counting; pots do not introduce custom ratios. V1 supports one Monzo bank account per user, accepting only Monzo-format CSV statement files; multi-account and multi-provider consolidation is outside v1 scope.
- Security-first: the app handles highly sensitive personal financial data and a public hosted instance is in scope. Security outranks convenience in every decision.
- Validate all inputs: every user input, including each uploaded statement and every form field, must be validated and treated as untrusted.
- Full documentation: all code must be fully documented (public APIs, types and non-obvious logic), and the architecture and setup documented for contributors and self-hosters.
- Deployment governance: preserve secure self-hosting and account-free local-only v1 use.

**Principles to articulate**

1. **Code Quality** - consistent style, small focused units, no dead code; follow the C# standards (DI, async/await + CancellationToken, nullable, records, typed HTTP clients). Enforce with analysers / linting in CI.
2. **Testing Discipline** - changes land with tests. The budgeting core has unit tests with explicit, independently checked expected results; parsing has golden-file tests; key journeys have a few Playwright (C#) end-to-end tests. Use xUnit v3 + NSubstitute + built-in Assert only. Do not unit-test AppHost modelling.
3. **Maintainability** - clear module boundaries (parsing, detection, budgeting core, reporting); keep the budgeting core pure and I/O-free; prefer small, documented interfaces so the project is easy to contribute to.
4. **Security and Privacy by Default** - validate and sanitise all input; encrypt financial data at rest and in transit; require authentication and passkey support for all hosted instances, including single-user and multi-tenant deployments. Include local-only account-free mode in v1, never exposed over a network. Never log raw statements or account numbers; store the minimum and make deletion complete.
5. **Documentation as a Deliverable** - code, architecture and self-host/setup docs are part of "done", not an afterthought.
6. **Transparency and Openness** - public OSS repo, readable history, documented decisions; contributions must uphold these principles.

---

## Appendix B - Product outcomes for specification

These outcomes come from the original Spec Kit `/specify` prompt. They add acceptance detail for later slice specifications. Technology choices are out of scope here.

**Must:** supported Monzo CSV ingestion, explicit field mapping, clear errors and no silent loss; de-duplication; recurring detection/cadence and user confirmation/merge/split/reject; expense assignment and remembered corrections; two fixed presets, allocation and funding inputs; category health, required-income/limiting-category/balance/shortfall reports; confirmed recurring summary; plan/data export, permanent deletion, hosted accounts/passkeys and user isolation; local-only account-free mode.

**Should:** genuine one-off categorisation and transaction-level actual-spend breakdown with optional pot detail.

**Could:** period-to-period trends.

One-off handling, when provided, must never forecast guessed purchases. Other-bank/multi-account support remains outside v1. Require GBP, minimal collection, encryption at rest/in transit, validated inputs, no third-party financial-data sharing, no raw-statement/account-number logging, safe self-hosting, accessible responsive keyboard operation and user-controlled data portability.

**Target users**

- The "lazy believer": uses pots, may upload several months of statements at the last minute and wants a low-effort current-period check. Remains the primary audience.
- Future audience: the non-Monzo pots budgeter. Other banks' statement layouts, with or without native pots, may be considered after v1; they are not supported in v1.
- Deployment audience: the self-hoster, privacy-conscious and wanting to run their own instance; not a replacement for the primary budgeting persona.

**Inclusive workflows:** Support self-employed users, multiple income sources and irregular receipt dates without requiring a fixed payday. Budget periods are independent of pay schedules. Users choose a period and confirm expected or estimated income; actual receipts remain distinct from forecasts. Preserve low-effort, occasional budgeters as the primary audience while allowing frequent or daily review of the same plan and reports. No mandatory review cadence or live-bank-data promise.

**Core user stories**

1. Upload one or more Monzo-format CSV statement files for a single Monzo account per user. Accept different or overlapping periods for that account, de-duplicate imports and clearly report errors. Reject unsupported formats, other banks' CSV layouts and identifiable different-account files without importing their transactions. If account identity is absent, require explicit user confirmation. Never silently drop transactions.
2. Have the app detect recurring income and recurring expenses automatically, including weekly, fortnightly and monthly income. Confirm variable or ad-hoc income without requiring recurrence or a fixed payday. Recommend at least three months for normal automatic recurring-payment detection, but allow first use with one month and user-led identification. Allow monthly incremental uploads and optional multi-year history for annual payments; do not promise complete detection.
3. Confirm, merge, split or reject each detected pattern, and assign it to a budget category (Needs / Wants / Savings & Debt) and, optionally, a bank pot mapped to that category and a tag. Income patterns define sources and allocation splits, not expense assignments.
4. Default to 50/30/20; let the user select 75/15/10 as the alternative preset.
5. Record amounts already set aside separately from planned future funding, directly against a budget category or in a bank pot mapped to it. Imported statements do not move money or establish live bank-pot balances.
6. See budget allocations, recorded funding, actual activity and under/over for the three budget categories, with optional mapped bank-pot detail. Count each direct or mapped-pot amount once only in its category total.
7. See required income for each budget category, the overall requirement and shortfall, and the limiting budget category driving a ratio-related shortfall, with contributing bank-pot detail. Preset percentages apply only to budget categories, not independently to bank pots.
8. Get a clear yes/no and monetary gap on whether planned income and commitments for the same period fit the chosen ratio; keep actual receipts and activity separate.
9. Be warned when a budget category is projected to run short within a selected budget period or forecast horizon, with optional bank-pot funding detail; no single next payday is required.
10. Export their current plan and stored transaction data, and permanently delete their data. These are mandatory v1 outcomes.

**Budget and report semantics:** For the selected period, compute Needs/Wants/Savings & Debt allocations from total budgeted income and the chosen preset. Amounts allocated to mapped pots plus any amount not assigned to a pot must not exceed their category budget. Record funding already set aside separately from planned future funding; combine direct-category and mapped-pot amounts once only. Show allocation, recorded funding, actual spending and under/over as separate measures. Assess required income and the limiting factor at category level, not per-pot independent ratios; show overall shortfall and a qualified yes/no budget-balance conclusion with a monetary gap. Planned income and commitments use the same selected date range, while actual receipts remain separate; include weekly expected receipts by dates, not an assumed four per month. Disclose statement-history gaps and uncertain income dates/amounts, and never imply costs are covered by money not yet received.

**Reporting and priorities:** Display the complete confirmed recurring-income/expense summary, including cadence, fixed or variable amounts, expense assignments and income splits; separate unconfirmed suggestions. Remember assignments and corrections on re-upload (Must). Export the plan and transaction data (Must). Local-only account-free single-user mode is Must for v1; every hosted instance requires authentication and passkey support, even for one user. Multi-account and multi-provider consolidation remains out of scope for v1; trend reporting remains Could. Default forecasting to three months with user override; recommend three months for normal automatic recurring-payment detection without blocking one-month onboarding. Permit incremental monthly and multi-year history, use user-led confirmation with short history and disclose annual-payment detection limits. Genuine one-offs remain actual-only; confirmed recurring variable spending uses the last three months' average monthly total or available shorter history, with labelled coverage and user correction.

**Forecasting and spending:** Default to a three-month look-ahead, with user override. Genuine one-off spending is actual-only once it occurs, with no guessed forecast. Confirmed recurring spending may be fixed or variable, including irregular grocery purchases. Estimate recurring variable spending from the average monthly total over the last three months, or the available history when shorter; label the history and limitations and allow correction. Keep estimates separate from actuals and irregular income user-confirmed.

**Operational outcomes and staging:** Keep v1 budgeting scope unchanged. Support inexpensive local development and testing without a cloud account, while preserving account-free local-only use and mandatory authentication on every hosted instance. A non-critical private preview may sleep between sessions; show a clear starting/retry state and disclose temporary unavailability rather than implying continuous service. Initial public use must retain durable data and sign-in continuity across restarts. Commercial availability is a conditional later decision, not a v1 commitment: agree measurable availability, recovery and capacity acceptance criteria before launch. Do not name cloud services, database providers, deployment APIs or SKUs in the specification.

**Data lifecycle acceptance:** Reject uploads that exceed documented size/row limits without partial imports. A failed import must not leave a partially committed transaction set; overlapping successful imports remain de-duplicated and reconciled. Do not retain raw CSV files after processing; exports are generated from required stored data. Reauthenticate before sensitive account/data actions. Deletion removes live user financial data and associated account credentials, invalidates sessions and leaves no financial audit payload. Explain that protected backups expire under a disclosed retention policy rather than promising immediate row-by-row erasure from backups.

**Hosted release acceptance:** Verify sign-in after restart and deployment; verify user isolation, import rollback, authenticated export/deletion and recovery safeguards. Restore a backup in a controlled environment and prove required data can be recovered. For a future commercial release, verify deployment/reconnect behaviour under concurrent sessions and the agreed failure/recovery objectives. Do not present increased replica counts alone as an availability guarantee.

**Key outcomes / acceptance**

- A new user can go from upload to an initial plan in under 10 minutes for a straightforward setup, including pattern confirmations and required budget and funding inputs. Bank-pot setup is optional and is not a prerequisite.
- Imported transactions reconcile to source totals after explicitly accounting for duplicates; no transaction is silently dropped.
- Re-uploading later auto-categorises known payees.
- Any stored financial data is handled as highly sensitive (a public hosted instance is in scope): encrypted, access-controlled, deletable, exportable. Passkey registration and sign-in are mandatory v1 outcomes.

**Explicitly out of scope for v1**

- Live bank / Open Banking integration, non-CSV imports, other banks' CSV layouts, multiple bank accounts per user and consolidation across financial providers. V1 accepts only Monzo-format CSV files from one Monzo account; other formats and more complex situations are possible future work.
- Any budget model other than 50/30/20 and 75/15/10, including custom ratios.
- Multi-currency (assume GBP), investment tracking, tax, or financial advice.
- Native mobile apps (responsive web is enough).

---

## Durable engineering constraints for later plans

These constraints come from the original plan and standards appendices. They affect later `/speckit-plan` work. They are not a substitute for a regenerated constitution. Azure SKUs, AppHost resource APIs, SQL topology and cloud stage sizing from the original appendices are omitted here and must be re-planned after constitution regeneration.

- Separate concerns into statement parsing, recurrence detection and categorisation, a budgeting/calculation core, and reporting.
- Keep the budgeting core a pure, I/O-free library so preset maths and shortfall / limiting-category logic can be unit-tested against explicit, independently checked expected results.
- Define under/over, monetary gaps, rounding and ties explicitly. Test category-only budgets, three category-named pots and several expense-specific pots.
- Document how partial months are normalised so missing history is not treated as zero spending.
- Parse Monzo CSV with a maintained library and an explicit, validated column mapping. Generic CSV and other banks' layouts are not v1 inputs.
- Do not retain raw CSV files after processing. Stream parse, validate account association, de-duplicate, then commit atomically. Clear temporary material on success, failure and cancellation.
- Use synthetic or properly anonymised test data. Never commit personal statement exports.
- Golden-file tests for Monzo CSV parsing; independently checked expected results for budgeting fixtures.
- Do not unit-test Aspire AppHost modelling.
- Original testing intent included a small number of Playwright (C#) journeys for key workflows, including passkey registration and sign-in. Confirm this against the regenerated constitution before implementation.
- House UI intent: BlazorBlueprint components, Lucide icons, and included chart components, with keyboard, overlay focus, responsive layout and light/dark contrast checked on key journeys.
- C# house patterns: DI, async/await with CancellationToken, nullable reference types, records for immutable DTOs, typed HTTP clients.
- Testing house patterns: xUnit v3, NSubstitute, built-in Assert only.

---

## References

- Monzo, The Book of Money
- GOBankingRates, The 75/15/10 Budgeting Rule: What To Know
- GitHub Spec Kit documentation
- BlazorBlueprint official LLM documentation
