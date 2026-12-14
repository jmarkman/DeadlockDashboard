# Post-Deployment Loose Ends

A question-and-answer walkthrough of the tidying steps after creating the Static Web App, Function App and SQL database: CORS, the Log Analytics daily cap, the Function App's maximum instance count, and a budget alert.

---

## Q: Let's start with CORS on the Function App.

CORS controls which **websites** a browser will let call your Function App. The Angular app is served from the Static Web Apps domain and calls the Function App's domain. Those are different origins, so the browser blocks the calls unless the Function App explicitly allows that origin.

**Steps:**

1. **Static Web App → Overview:** copy the **URL**, something like `https://<name>-<random>.<n>.azurestaticapps.net`.
2. **Function App → API → CORS:**
   - Add that URL under **Allowed Origins**, exactly as copied: `https://` included, **no trailing slash**, no path.
   - Leave **Enable Access-Control-Allow-Credentials** **off** unless the app uses cookies or logins.
   - **Don't** add `*`. That would let any website call your API from visitors' browsers.
   - Remove any example entries that are already there and that you don't need.
3. **Save.**

**Things to know:**

- **Local development doesn't need CORS** when the Angular dev server proxies `/api` calls, because the browser only ever talks to the same origin, `localhost:4200`.
- **Static Web Apps preview environments** (staging sites for pull requests) get their own hostnames, so their calls would be blocked unless you add each one.
- **Custom domain later:** add it as another allowed origin.
- **Configure CORS in one place only:** use the portal setting and don't also add CORS handling in your code. Both adding headers can cause duplicate-header errors.
- **CORS isn't security for the API:** it only stops *browsers* on other sites from calling it. Tools like curl ignore it, so public endpoints should stay read-only.

**To check it worked:**

```powershell
curl.exe -s -D - -o NUL -H "Origin: https://<your-swa-url>" https://<func-default-domain>/api/<function-name>
```

Look for `Access-Control-Allow-Origin: https://<your-swa-url>` in the response headers. Retry with a made-up origin, and that header should be missing.

---

## Q: Next, the daily cap on the Log Analytics workspace. Do I set that from the App Insights resource?

Set it **on the Log Analytics workspace**, since that's where the data is stored and billed. App Insights has its own daily cap setting too, and the lower of the two applies.

**Steps:**

1. **Log Analytics workspace → Settings → Usage and estimated costs → Daily cap.**
2. Turn it **On** and enter the limit in GB/day.
3. Optionally, **App Insights → Usage and estimated costs → Daily cap:** set the same value or higher, so it doesn't cut off earlier than you expect.

**What value to choose:** Log Analytics includes about **5 GB/month free**, roughly **0.16 GB/day**. A cap of **0.15 GB/day** keeps you inside the free allowance. A small app will likely use a few megabytes a day.

**What happens when the cap is hit:** collection **stops until the daily reset time** shown on that page, and telemetry in that window is **lost, not delayed**. It's only a safety net for runaway logging, such as a bug logging in a tight loop. Hitting it means something is wrong.

**Optional:** on the same page, create an **alert for when the daily cap is reached**, so data doesn't go silently missing.

---

## Q: The workspace's minimum cap is 0.023 GB, but App Insights only takes whole numbers (defaulting to 100 GB/day). How low should the App Insights cap be?

Set App Insights to **1** (the smallest whole number), or leave it at 100. Either way, the **workspace cap is the one that actually limits you**.

- With the workspace at **0.15 GB/day**, data stops being stored once the workspace reaches 0.15 GB, whatever App Insights allows. The lower cap always wins.
- So the App Insights cap is just a backup. Setting it to **1** is a little tidier, in case the workspace cap is ever removed or raised by mistake.
- Don't try to make the App Insights cap match 0.15 exactly. If the field won't accept decimals, there's nothing to gain.

The workspace's 0.023 GB minimum doesn't matter here; 0.15 is well above it.

**About the "send an email when the daily cap is reached" checkbox on the App Insights page:** that alert belongs to the **App Insights** cap (1 GB/day), so it will almost never fire. If you want an email when the **workspace** cap is hit, create that alert on the workspace's **Usage and estimated costs → Daily cap** page. Leaving the App Insights checkbox ticked doesn't hurt.

---

## Q: Next, the maximum instance count on the Function App.

**Function App → Settings → Scale and concurrency.**

| Setting | Value | Why |
|---|---|---|
| **Maximum instance count** | **3** | Limits how many copies of the app can run at once, and therefore the cost of a traffic spike or bug. The default (100) is far more than a small app needs. The portal accepts values as low as 1. |
| **Always ready instances** | **0** | Any value above 0 keeps instances running, and billed, around the clock. 0 means occasional cold starts. |
| **HTTP concurrency per instance** | Default | Each instance already handles several requests at once. |
| **Instance memory** | 512 MB | Enough for a small app; see `deploying-func-app.md`. |

**Why 3 and not 1:** Flex Consumption runs **HTTP functions and timer functions on separate instances**. A limit of 1 could leave a timer function waiting while a public request has the only instance, or the other way round. A small number leaves room for both.

**What happens at the limit:** extra requests get throttled (slower responses or `429 Too Many Requests`) instead of starting more instances. Visitors see slowness rather than you getting a large bill.

---

## Q: Finally, the budget alert, which sounds more general than the Log Analytics and App Insights caps.

Yes, a budget is the general safety net: it watches **total spending** across everything, not one service's data volume. Important to know: **a budget only alerts you; it never stops or shuts anything down.** Caps (workspace daily cap, maximum instance count, SQL free-offer auto-pause) are what actually limit spending.

**Steps: Cost Management → Budgets → Add**

1. **Scope:** the project's **resource group**. This is where keeping every resource (including the Log Analytics workspace) in one resource group pays off, because their costs are all included.
2. **Reset period:** Monthly. Set the **expiration date** a few years out; it defaults to fairly soon.
3. **Amount:** something small, such as **$5/month**. When expected cost is about $0, any real spending is worth hearing about.
4. **Alert conditions:**

   | Type | % of budget | Catches |
   |---|---|---|
   | Forecasted | 100% | Spending *on track* to exceed the budget, giving you early warning |
   | Actual | 50% | Something is costing money at all |
   | Actual | 100% | The budget has been reached |

5. **Alert recipients:** your email. Action groups aren't needed.

**Things to know:**

- **Cost data is delayed** by roughly 8–24 hours, so alerts aren't real-time. The caps protect you in the meantime.
- **Optional:** add a second budget at the **subscription** level, for example $10. It catches anything created outside the resource group, such as a stray default workspace.

---

## Q: None of my resources are showing up in Cost Management.

That's expected for resources created the same day, and it doesn't stop you creating the budget.

**Why nothing shows yet:**

- **Cost data is delayed:** usage takes about 8–24 hours (sometimes up to 48) to show up in Cost Management.
- **Resources appear only after they've cost something:** cost views are built from billing records, not from a list of resources. Free-tier usage may show as $0 or not at all.
- **Check the scope:** the scope selector at the top of Cost Management might be on your billing account or a different subscription. Switch it to your subscription or the project's resource group.

**You can still create the budget now:** a budget's scope is the **resource group**, not individual resources. Create it at that scope and it will track whatever costs appear there later.

**If the Budgets page itself is unavailable or greyed out:** some subscription types restrict Cost Management, for example certain free trials, sponsorships, or credit-based offers. Check your offer under **Subscriptions → your subscription → Overview**. If budgets aren't supported, a credit-based subscription usually has a **spending limit** that stops resources when the credit runs out, which acts as the safety net instead.

Check back the next day; the Function App, storage, and Log Analytics should appear, probably at $0.00 or a few cents.

---

## Summary checklist

| Item | Where | Value |
|---|---|---|
| CORS | Function App → API → CORS | The Static Web App URL only; no `*`; credentials off |
| Workspace daily cap | Log Analytics workspace → Usage and estimated costs → Daily cap | 0.15 GB/day |
| App Insights daily cap | App Insights → Usage and estimated costs → Daily cap | 1 GB/day (backup) |
| Daily cap alert (optional) | Log Analytics workspace → Daily cap page | Email when reached |
| Maximum instance count | Function App → Scale and concurrency | 3 |
| Always ready instances | Function App → Scale and concurrency | 0 |
| Budget | Cost Management → Budgets (resource group scope) | $5/month; forecasted 100%, actual 50% and 100% |
| Subscription budget (optional) | Cost Management → Budgets (subscription scope) | $10/month |
