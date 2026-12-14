# Deploying an Azure Function App (Flex Consumption)

A question-and-answer walkthrough of creating a Function App by hand with the Azure portal wizard, including the questions and pitfalls that came up along the way.

---

## Q: Would an app like this need 2 GB (2048 MB) of memory? I doubt we'd retrieve a gigabyte of data from the Deadlock API.

No. **512 MB** is plenty. Choose 512 MB, and move up to 2048 MB only if you see a problem.

The setting is the **memory size of each instance**, not how much data you can fetch. Each response from the Deadlock API is likely a few kilobytes to a few megabytes of JSON, and it gets written to SQL and then released. A small .NET 10 Functions app typically uses roughly 100–200 MB at rest, so 512 MB leaves plenty of room.

**Why go smaller:**

- **Cost:** Flex Consumption bills memory × execution time (GB-seconds). The free monthly grant is about 100,000 GB-s. At 2048 MB that's about 14 hours of execution; at 512 MB it's about 55 hours. A small app will use far less than either, but 512 MB leaves more room.
- **Mistakes cost less:** if a bug or abusive traffic pushes usage up, the bill grows four times more slowly.

**Trade-offs:**

- CPU is likely allocated in proportion to memory on Flex Consumption (512 MB gets less CPU than 2048 MB); check the current docs. Less CPU can mean somewhat **slower cold starts**, which matters more for a public HTTP API than for a timer job.
- Processing large batches in memory, such as backfilling a long match history, might need more.

You can change the size after creating the app, under **Scale and concurrency**, without redeploying.

---

## Q: The wizard creates a storage account and asks whether to configure blob service diagnostics now or later. What's recommended?

Choose **Later**, and leave it off unless you need it.

**What the setting does:** it sends a log entry for every read and write on the storage account to Log Analytics. Functions uses this storage account constantly in the background: timer locks, host coordination, and the deployment package for Flex Consumption. That means a steady stream of log entries you'd pay to collect but rarely look at. It could also use up a daily data cap on the Log Analytics workspace, crowding out the App Insights telemetry you actually care about.

**Why you don't need it:**

- Function failures, timer runs, and outgoing calls (SQL, external APIs) are already captured by App Insights.
- Basic storage **metrics** (request counts, errors, latency) are collected for free and don't depend on this setting.

**When to turn it on:** temporarily, to debug a storage problem. For example, if the app can't start because its managed identity is missing a role on the storage account (403 errors), enable it under the storage account's **Diagnostic settings**, find the cause, then turn it back off.

---

## Q: In the Networking section, should I enable virtual network integration? Would it affect the Function App's ability to talk to other Azure resources?

Leave virtual network integration **off**. It isn't needed for the Function App to reach other Azure resources.

**How the app reaches other resources without it:** it connects to the storage account, Azure SQL and App Insights over their public endpoints, using encrypted connections and its managed identity. That's normal and secure for a small public app.

**What VNet integration would add:** it only affects **outbound** traffic, sending it through a private network. That only pays off if you also lock the other resources down with **private endpoints**, which brings:

- A virtual network and a dedicated subnet.
- A private endpoint for each resource, at roughly $7–8/month each.
- Private DNS zones, plus more ways for startup to fail on a misconfigured network.

Flex Consumption lets you add VNet integration later if you ever need it.

**Things to get right without it:**

- **Public access** (inbound) on the Function App must stay **on** if a browser-based frontend calls it directly.
- **Azure SQL firewall:** Flex Consumption doesn't have fixed outbound IP addresses, so turn on **"Allow Azure services and resources to access this server"** when you create SQL. This rule lets any Azure-hosted client try to connect. Login still requires an authorized Entra identity, which is why managed identity matters.
- The storage account can keep public network access on, protected by the managed identity's role assignments.

---

## Q: The wizard offers to enable App Insights right away. I want it; should I do it here or wait?

Enable it **here**. You'll get the same setup as doing it later, with less work.

**What the portal does when you enable it:**

- Creates a workspace-based App Insights resource.
- Connects it to a Log Analytics workspace.
- Adds the `APPLICATIONINSIGHTS_CONNECTION_STRING` app setting to the Function App. Code that turns on the Azure Monitor exporter when that setting exists starts sending telemetry as soon as it's deployed.

**Watch out for:**

- **Where the workspace goes:** if you don't pick an existing Log Analytics workspace, the portal may create a `DefaultWorkspace-...` in a *different* resource group (see the next question).
- **Authentication:** if the portal offers Microsoft Entra (managed identity) authentication for App Insights, only use it if your code passes an Azure credential to the exporter. Otherwise, turning off connection-string (local) authentication quietly stops telemetry.
- **Settings to change afterward:** set a **daily cap** on the Log Analytics workspace (for example 0.1–0.5 GB/day), and add alert rules once there are functions worth alerting on.

---

## Q: There's no existing Log Analytics workspace. What happens if it goes into a different resource group from the one I created for the project?

Nothing breaks. Azure resources can reference each other across resource groups, so telemetry flows the same way. The downsides are housekeeping:

- **Budget and cost tracking:** a budget alert scoped to the project's resource group won't count the workspace's costs. Log Analytics data is the most likely cost to grow unexpectedly, so this matters most.
- **Cleanup:** deleting the project's resource group leaves the workspace behind. You'd have to remember to delete it separately.
- **Shared by accident:** the default workspace is named for the region (`DefaultWorkspace-<subscription>-<region>`). Future projects may reuse it automatically, mixing their data and their daily cap with this project's.
- **Clarity:** it's harder to see what belongs to the project at a glance.

**Recommended:** create the workspace in the project's resource group first. Go to **Create a resource → Log Analytics workspace**, choose the same resource group and region, and give it a name like `log-<project>`. Then pick it in the Function App's Monitoring tab.

**If it's already been created elsewhere:** you can move a Log Analytics workspace to another resource group (**Move → Move to another resource group**), and the App Insights connection keeps working.

---

## Q: I created the workspace while already in the middle of the Function App wizard. Will it show up?

It might not. Portal wizards usually load their dropdown lists once, when the tab first opens. Try these in order:

1. **Check that the workspace finished deploying** (the bell icon at the top of the portal). It should be in the **same subscription and region** as the Function App, because the dropdown may only list workspaces in that region.
2. **Refresh the dropdown without losing your progress:** on the Monitoring tab, set "Enable Application Insights" to **No**, then back to **Yes**. Or choose **Create new** for App Insights. The panel that opens often loads its own workspace list.
3. **If it still doesn't show:** finish the wizard with App Insights **turned off**. Afterward, go to **Function App → Monitoring → Application Insights → Turn on Application Insights**, create a new App Insights resource there, and select your workspace.

Option 3 ends up exactly the same as doing it in the wizard, including the `APPLICATIONINSIGHTS_CONNECTION_STRING` setting, so you don't need to restart the wizard.

---

## Q: On the Deployment step, what's "basic authentication"? It's disabled by default.

"Basic authentication" means a username and password for the app's deployment endpoints (FTP and the deployment service). It's what a **publish profile** (`.PublishSettings`) uses. **Leave it disabled.**

**Why leave it off:**

- It's a long-lived password that anyone can use to replace your code if it leaks.
- Microsoft now disables it by default and recommends Microsoft Entra-based deployment instead.

**What still works with it off:**

- **Visual Studio Publish:** signs in with your Azure account, so no password is needed.
- **GitHub Actions:** uses OIDC (`azure/login` with a federated credential), so no secret is stored. If the wizard's continuous deployment option asks how to authenticate, choose **user-assigned identity** or OIDC, not basic authentication.
- **`az` CLI and `func azure functionapp publish`:** also use your Azure sign-in.

**What stops working:**

- **Downloading a publish profile** and publishing with it, including `azure/functions-action` given a publish-profile secret.
- **FTP uploads.**

---

## Q: On the Authentication tab, I'm setting the type to Managed identity. There's "Host storage" and "Deployment storage"; one has a name I recognize and the other looks auto-generated.

Yes, choose **Managed identity** for the storage settings. The two entries are different uses of storage:

| Setting | What it's for | The name you see |
|---|---|---|
| **Host storage** | The Functions runtime's own storage (`AzureWebJobsStorage`): timer locks, host coordination and internal state | The storage account you created or recognize |
| **Deployment storage** | Where Flex Consumption keeps your **deployed code package** (a zip). Each deploy uploads a new zip here, and the app runs from it. | A **blob container** with a generated name (something like `app-package-<app>-<random>`), usually in the same storage account |

The generated name is fine to keep. It's only a container name, and nothing in your code refers to it.

**On this tab:**

- **Storage authentication:** Managed identity for both. The wizard should assign the identity the storage roles it needs. If the app later fails to start with 403 errors, check those role assignments first.
- **App Insights authentication (if offered here):** keep **connection string** unless your code passes an Azure credential to the Azure Monitor exporter. Switching App Insights to managed-identity-only would otherwise quietly stop telemetry.

---

## Q: The wizard asks me to create a managed identity. Is that identity tied to the Function App?

It's **attached** to the Function App but not **owned** by it. An identity the wizard *creates* is a **user-assigned** managed identity: a separate Azure resource that the Function App is then given permission to act as.

| | System-assigned | User-assigned |
|---|---|---|
| Where it lives | Part of the app; you turn it on with a toggle | Its own resource in the resource group |
| Lifetime | Deleted when the app is deleted | Survives if you delete or recreate the app |
| Can be shared | No, one per app | Yes, can be attached to several resources |
| Role assignments | Lost if the app is recreated | Kept, because they belong to the identity |

**One thing to know:** an app can have several user-assigned identities, so code must say *which* one to use by its **client ID**:

- **Storage:** the wizard sets this up for you (`AzureWebJobsStorage__credential=managedidentity` and `AzureWebJobsStorage__clientId=<id>`).
- **SQL:** add the client ID to the connection string, for example `Authentication=Active Directory Managed Identity; User Id=<client-id>`, or set an `AZURE_CLIENT_ID` app setting if you use `DefaultAzureCredential`.

The client ID isn't a secret, so it can sit in app settings.

---

## Q: What's the benefit of a user-assigned identity here? System-assigned seems easier to throw away but has a setup penalty.

The main benefit is avoiding a chicken-and-egg problem, which is the setup penalty you noticed.

**Why system-assigned is awkward on Flex Consumption:** a system-assigned identity doesn't exist until the Function App exists. But the app needs storage access *as it's being created* (host storage and deployment storage). So the wizard can't grant roles to an identity that doesn't exist yet. With system-assigned you'd have to either:

- start with storage connection strings (secrets) and switch to managed identity afterward, or
- create the app, turn the identity on, assign the roles, update the settings, and restart.

**Why user-assigned avoids it:** the identity is created *first*, gets its storage roles, and then the app is created already using it. It works on the first start. That's why the Flex Consumption wizard offers it.

**Other benefits:**

- **Recreating the app is painless.** If you delete and recreate the Function App, the role assignments survive.
- **SQL setup happens once.** A database user created for the identity (`CREATE USER [name] FROM EXTERNAL PROVIDER`) keeps working. A recreated system-assigned identity is a *new* identity, so you'd have to redo that user and its permissions.

**Throwing it away:** deleting the resource group removes the user-assigned identity along with everything else, so cleanup isn't harder.

**Costs:** one more resource in the resource group, and the client ID settings described above, which the wizard handles for storage.

---

## Q: The wizard's GitHub Actions workflow failed with "No subscriptions found". What happened?

The workflow log showed:

```
Federated token details:
 issuer - https://token.actions.githubusercontent.com
 subject claim - repo:<owner>/<repo>:ref:refs/heads/main
 audience - api://AzureADTokenExchange
Attempting Azure CLI login by using OIDC...
Error: No subscriptions found for ***.
Error: Login failed with Error: The process '/usr/bin/az' failed with exit code 1.
```

**The GitHub-to-Azure sign-in is working; the identity just has no permissions it can see.** If the federated credential (the OIDC trust between GitHub and the identity) were wrong, the error would be an `AADSTS70021`/`AADSTS700213` message about no matching federated identity. Instead, Azure accepted the token, and `az login` then found **no subscription where that identity has a role**.

**Likely causes, most likely first:**

1. **Role assignments haven't taken effect yet.** They can take a few minutes after the wizard creates them. Rerun the failed job (**Actions → the run → Re-run jobs**). *This was the actual fix here.*
2. **The role is missing, or scoped too narrowly.** Find the identity the workflow uses (its `client-id` secret, `AZUREAPPSERVICE_CLIENTID_...`), open its **Azure role assignments**, and if nothing is listed, add **Website Contributor** scoped to the resource group. Resource group scope is the most reliable, because `az login` then finds the subscription.
3. **The wrong subscription ID secret.** Check that `AZUREAPPSERVICE_SUBSCRIPTIONID_...` matches the subscription the resource group is in.

**If the role is only scoped to the Function App** and you want to keep it that narrow, add `allow-no-subscriptions: true` under `with:` in the workflow's `azure/login` step.

**Also:** the wizard commits a workflow file (`.github/workflows/main_<app>.yml`) directly to the GitHub repo. Run `git pull` before your next local commit to avoid a conflict, and check that the workflow's paths point to the Functions project folder (for example `src/Api`), not the repo root.

---

## Q: There are two managed identities: one I named and one that looks auto-generated. Why?

The two identities have different jobs. Keep both; separating them is good practice.

| Identity | Job | Used by |
|---|---|---|
| **The one you named** | **Runtime:** what the *running* app uses to reach storage and SQL | The Function App |
| **The generated one** (likely `<app>-id-xxxx`) | **Deployment:** what *GitHub Actions* signs in as to upload new code | The workflow's `azure/login` step |

Keeping them separate follows least privilege: the running app can't redeploy itself, and the deployment pipeline can't read your data.

**To confirm which is which:**

1. Open the generated identity → **Federated credentials**. You should see one for GitHub (your repo, branch `main`). This confirms it's the deployment identity.
2. Open its **Azure role assignments**. It needs a deployment role such as **Website Contributor**. If it's missing, the workflow fails with "No subscriptions found".

Don't give the deployment role to the runtime identity. Its client ID isn't the one the workflow uses, and it would mix the two jobs.

---

## Pitfalls checklist

| Pitfall | Avoid it by |
|---|---|
| Paying for memory you don't use | Start at 512 MB; resize later under **Scale and concurrency** |
| Log Analytics costs from storage logs | Skip blob diagnostics; enable temporarily only when debugging |
| VNet complexity and cost with no benefit | Leave VNet integration off; enable "Allow Azure services" on the SQL firewall |
| Log Analytics workspace in the wrong resource group | Create the workspace in the project resource group *before* starting the wizard |
| New workspace not shown in the wizard | Toggle App Insights off and on, or enable App Insights after creation |
| Silent loss of telemetry | Keep App Insights on connection-string authentication unless the code passes an Azure credential |
| Leaked publish profile password | Leave basic authentication disabled; deploy with Entra/OIDC |
| System-assigned identity can't access storage during creation | Use the wizard's user-assigned identity |
| "No subscriptions found" in GitHub Actions | Wait a few minutes for role assignments to take effect, then rerun; otherwise check the deployment identity's roles |
| Local commits conflict with the wizard's workflow file | `git pull` after creating the app |
