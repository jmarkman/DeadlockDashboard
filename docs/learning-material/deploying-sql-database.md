# Deploying an Azure SQL Database (Free Offer)

A question-and-answer walkthrough of creating an Azure SQL logical server and a serverless database with the portal wizard, set up so a Function App can connect with a managed identity.

---

## Q: When I create the database server, should I set the authentication method to "Entra-only" so the app can use its managed identity?

Yes, choose **Microsoft Entra-only authentication**. It turns off SQL username/password logins entirely, so the managed identity is the only way the app gets in.

**During creation:**

- **Set an Entra admin:** choose **your own user account**, not the managed identity. The admin is who creates database users, and you'll need to sign in as yourself to do that.
- **Free offer:** when creating the database, click **Apply offer**. Under "behavior when the free limit is reached", choose **Auto-pause the database until next month**, so you're never charged by surprise.
- **Networking:** turn on **"Allow Azure services and resources to access this server"** and add **your current client IP** (see the next question).

**After creation, give the identity access to the database.** Run this in the portal's **Query editor**, Visual Studio, or SSMS, signed in as the Entra admin, against the database (not `master`):

```sql
CREATE USER [<runtime-identity-name>] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [<runtime-identity-name>];
ALTER ROLE db_datawriter ADD MEMBER [<runtime-identity-name>];
```

- Use the identity the **running app** uses, not the identity GitHub Actions uses to deploy.
- Skip `db_owner` or `db_ddladmin` for the app. Run schema changes yourself or from a deployment step, so the running app can't change tables.

**Local development is unaffected:** a local SQL container (for example, one started by Aspire) still uses a generated SQL password. Only the connection string differs between local and Azure, and that comes from configuration.

---

## Q: For the `CREATE USER` query, should the runtime identity name be my existing managed identity, or a new one just for SQL access?

Use your **existing** runtime identity. Don't create a new one for SQL.

**Why one identity is enough:** a managed identity represents *the app*, not a single permission. Access is granted separately on each resource: storage roles on the storage account, database roles in SQL. A second identity wouldn't add any isolation, because the same Function App would hold both identities; anyone who compromised the app would get both. It would just mean another client ID to configure.

**What to type:** the identity's **exact name** as shown on its resource page in the portal, inside square brackets (needed if the name contains hyphens):

```sql
CREATE USER [my-app-runtime-id] FROM EXTERNAL PROVIDER;
```

If SQL complains that the name is ambiguous or can't be found (for example, two Entra objects share that name), use its **Object (principal) ID** from the identity's **Overview** page instead:

```sql
CREATE USER [my-app-runtime-id] FROM EXTERNAL PROVIDER
    WITH OBJECT_ID = '<object-principal-id>';
```

The app's connection string later uses that same identity's **Client ID**. That's the second ID shown on the same Overview page:

| ID on the identity's Overview page | Used for |
|---|---|
| Object (principal) ID | `WITH OBJECT_ID` in `CREATE USER`, if the name doesn't resolve |
| Client ID | The app's connection string (`User Id=<client-id>`) or `AZURE_CLIENT_ID` |

---

## Q: What should "Connectivity method" be? I'll want to access the database, and so will my Azure resources.

Choose **Public endpoint**.

| Option | Meaning | Fit |
|---|---|---|
| No access | No network access until you configure it later | No: blocks both you and the app |
| **Public endpoint** | Reachable over the internet, but **only** from addresses the firewall allows | **Yes** |
| Private endpoint | Reachable only from inside a virtual network | No: needs a VNet setup the Function App doesn't use |

With **Public endpoint** selected, two firewall switches appear. Turn both on:

- **Allow Azure services and resources to access this server:** lets the Function App in, since Flex Consumption has no fixed outbound IP address.
- **Add current client IP address:** lets *you* in from your machine.

Leave **Minimum TLS version** on 1.2.

**Pitfall:** home IP addresses change over time. If you suddenly can't connect from Visual Studio or SSMS, update the rule under **SQL server → Networking**. The portal's Query editor usually offers to add your IP for you.

It's not risky despite being "public": the firewall decides who can *reach* the server, and Entra-only authentication decides who can *log in*. Both have to pass.

---

## Q: Should "Connection policy" stay on Default?

Yes, keep **Default**. The connection policy decides how traffic reaches the database after the first handshake:

| Policy | How it works |
|---|---|
| **Proxy** | All traffic goes through Azure's gateway on port 1433. Simple, slightly slower. |
| **Redirect** | After the first contact, the client connects directly to the database's host (ports 11000–11999). Faster. |
| **Default** | **Redirect** for clients inside Azure (such as a Function App), **Proxy** for clients outside Azure (you at home). |

Default suits both: the Function App gets the faster route, and a home connection uses only port 1433, which home networks rarely block.

The only reason to change it would be a restrictive network, such as a corporate firewall blocking ports 11000–11999 for a client inside Azure.

---

## Q: The Security page asks me to create or configure a server identity. Is this a new managed identity?

No, you don't need it. Skip it and leave it unconfigured. It's easy to mix up with the app's identity, but it works in the opposite direction:

| Identity | Direction | Purpose |
|---|---|---|
| The app's runtime managed identity | App → SQL | How the Function App **logs into** the database |
| **Server identity** | SQL → other Azure services | How the SQL server **itself** reaches out, for example to Key Vault for customer-managed encryption keys, or to storage for auditing |

None of those features are needed for a small app. Creating database users from Entra identities (`CREATE USER ... FROM EXTERNAL PROVIDER`) works without it when you run it signed in as yourself, the Entra admin. Don't attach the app's runtime identity here either; that would make the SQL server act *as* your app.

**Other settings on the same page:**

- **Microsoft Defender for SQL:** choose **Not now** or off. It costs roughly $15/month and isn't covered by the free offer.
- **Ledger:** off.
- **Transparent data encryption:** keep the default, a service-managed key. Data is still encrypted at rest.

---

## Q: Under "Additional settings", what's "Database collation"? The help text says it defines the rules for sorting and comparing data, but that doesn't explain what it does.

Collation is the database's rules for deciding whether two pieces of text are **equal** and what order they **sort** in. The name describes the rules. Take the default, `SQL_Latin1_General_CP1_CI_AS`:

| Part | Meaning | Example effect |
|---|---|---|
| `Latin1_General` | Alphabet and language rules | Sort order for Western European characters |
| `CP1` | Code page 1252 | Which characters fit in non-Unicode `varchar` columns |
| **`CI`** | **Case-insensitive** | `WHERE Hero = 'abrams'` matches `Abrams`; a unique index won't allow both `Abrams` and `abrams` |
| **`AS`** | **Accent-sensitive** | `'café'` and `'cafe'` are different values |

In practice it affects `WHERE`, `ORDER BY`, `GROUP BY`, `DISTINCT`, `LIKE`, and unique constraints on text columns. A `_CS` (case-sensitive) collation would make `'Abrams' = 'abrams'` false, which would quietly break lookups that don't match the casing exactly.

**Recommendation: keep the default.**

- It's what nearly everyone uses, and case-insensitive matching suits lookups like names.
- A local SQL Server container uses the same default, so local and Azure behave the same.
- It's hard to change later; you'd have to recreate the database. That's why picking it deliberately now is worthwhile.

**Related tip:** store text that can contain any characters, such as Steam display names, in `nvarchar` (Unicode) rather than `varchar`. Then the code page doesn't matter and nothing gets turned into `?`.

---

## Summary: wizard settings

| Page | Setting | Value |
|---|---|---|
| Basics (server) | Authentication method | Microsoft Entra-only, with yourself as the Entra admin |
| Basics (database) | Free offer | Apply offer; auto-pause when the free limit is reached |
| Networking | Connectivity method | Public endpoint |
| Networking | Allow Azure services and resources | Yes |
| Networking | Add current client IP address | Yes |
| Networking | Connection policy | Default |
| Networking | Minimum TLS version | 1.2 |
| Security | Server identity | Not configured |
| Security | Microsoft Defender for SQL | Not now / off |
| Security | Ledger | Off |
| Security | Transparent data encryption | Service-managed key (default) |
| Additional settings | Database collation | `SQL_Latin1_General_CP1_CI_AS` (default) |
| After creation | Database user | `CREATE USER ... FROM EXTERNAL PROVIDER` for the runtime identity, with `db_datareader` and `db_datawriter` |
