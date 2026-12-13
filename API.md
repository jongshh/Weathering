# Weathering API for modders

**API v1, frozen.** First released with Weathering 1.0.0. v1 will not change; later versions only add. The last additions
came with Weathering 1.0.3.

Weathering draws moss, stains, soot, rust, sand dust and ivy on buildings as they age. It works out by itself what
weathers, how fast, and how each building is drawn, so most mods need nothing from this page. This API is for the rest:
keep weathering off your building, change how fast it comes, say what your material is, tell Weathering about a picture
it cannot follow by itself, or read how weathered something is. Only Weathering decides what is drawn.

Everything below is the whole contract. Anything not written here is internal and can change in any update. Do not use
reflection or Harmony on Weathering's internals: it is not supported and will break.

Using this API and the example code on this page in your own mod needs no permission.

- [1. Getting started](#1-getting-started)
- [2. How Weathering sees a building](#2-how-weathering-sees-a-building)
- [3. Recipes](#3-recipes)
- [4. Reference](#4-reference)
- [5. Vocabulary](#5-vocabulary)
- [6. Failures, timing and lifetimes](#6-failures-timing-and-lifetimes)
- [7. Compatibility promise](#7-compatibility-promise)

---

## 1. Getting started

There are two parts: a **Def extension** you write in XML, and a **code API** you call from C#. Most things are done in
XML alone.

### XML only (no dependency)

Put the extension on your own def with `MayRequire`. Without Weathering the game skips it.

```xml
<ThingDef ParentName="BuildingBase">
  <defName>MyMod_Hologram</defName>
  ...
  <modExtensions>
    <li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
      <exclude>true</exclude>
    </li>
  </modExtensions>
</ThingDef>
```

To say something about a def of another mod, add the extension with a patch
([recipe](#patch-the-defs-of-another-mod)).

### Code

In `About.xml`, load after Weathering:

```xml
<loadAfter>
  <li>jongsh.weathering</li>
</loadAfter>
```

**A. No reference (enough for reading).** Find the type by name and bind what you use. No member name is overloaded.

```csharp
Type api = GenTypes.GetTypeInAnyAssembly("Weathering.Api.WeatheringApi");
if (api != null)
{
    var describe = (Func<Pawn, string>)Delegate.CreateDelegate(typeof(Func<Pawn, string>), api.GetMethod("DescribeSurroundings"));
}
```

`IsActive`, `DescribeSurroundings` and `Invalidate` use game types only and bind this way. The others use Weathering's
own types and need a reference.

**B. A reference.** Reference `1.7/Assemblies/Weathering.dll` and keep every API call where it is not loaded without
Weathering: an assembly that `LoadFolders.xml` only loads with `IfModActive="jongsh.weathering"`, or at least a class of
its own that you only touch after `ModsConfig.IsActive("jongsh.weathering")` is true.

The assembly's binding version is `1.0.0.0` and stays so for every later Weathering release, so your reference does not
break on an update.

### Your owner name

The two `Register...` calls take an `owner`: use your packageId, for example `author.mymod`.

- One factor per owner. One drawing per owner and class. A second registration returns `false`.
- Owners are not checked against your mod. The name appears in the log when your function fails.

### When to register

Register once, after loading: a `[StaticConstructorOnStartup]` class, or `LongEventHandler.ExecuteWhenFinished`.

Registration never closes, but a registration does not redraw what is already on screen. Registrations stay until the
game closes; there is no unregistering. To switch your function off, return early from it.

### Checking what is there

- `WeatheringApi.Version` is `1`. It is a constant, so a mod built against a reference carries the value it was built
  with.
- XML fields added after 1.0.0 are marked in the [reference](#4-reference). An older Weathering does not know them: the
  game logs an XML error for each and ignores the field.

### Ground rules

- Main thread only.
- The API reads and registers. It never writes to a save, and your functions must not change the game either.
- Reads answer with zeros or an empty string for `null`, for a thing that does not weather, while Weathering is switched
  off, and after an internal failure (logged once).
- `Register...` returns `false` for a missing argument.

---

## 2. How Weathering sees a building

### Channels

Six kinds of marks, each with an amount from 0 to 1.

| Channel | In the API | Comes from |
|---|---|---|
| Moss | `moss` | Age, where it is wet and warm. |
| Stains | `grime` | Age. |
| Soot | `soot` | Fire nearby: campfires, torches, generators, burned floors. Not age. |
| Rust | `rust` | Age, on things made of a metal that rusts. |
| Sand dust | `dust` | Age, in hot dry places with sand. Takes the place of moss there. |
| Ivy | not in v1 | Grows where moss grows. Follows every moss factor on this page. |

### What weathers

- Walls, and floors and bridges near them.
- Buildings the game prints into the map mesh: furniture, equipment, fences, things on walls.
- Buildings drawn every frame, doors, turret tops, the blades and wheels of generators.

Left out by rule: anything on the conduit layer, and things that use no hit points and are not built from materials.
Floors and bridges are terrain, not things: this API does not reach them.

### How an amount is worked out

1. Weathering's model: age since the building was built or last restored, whose it is, whether it stands outdoors or
   under a roof, the climate, and the player's settings.
2. The material: its kind (wood, stone, a rusting metal, ...) sets how fast each channel comes. The player tunes the
   kinds in the settings.
3. The factors of the building's def (`mossFactor` and the others).
4. The functions other mods registered (`RegisterFactor`), in the order they registered.
5. The result is kept between 0 and 1.

The player goes first. A building the player left out, or a def that says `exclude`, shows nothing, and no registered
function is asked about it.

Amounts grow only once per update period (a setting, 15 days by default). Inside a period they only go down: fire,
damage and restoring clear them. So a change you make to a factor shows at the next period, or when you call
`Invalidate`.

### How a picture is followed

Marks follow the outline of the building's own picture. Weathering reads that from the texture; you supply nothing.

- **Printed buildings** are followed by what the game prints. A class of a mod that overrides `Print` is followed by
  what it really printed.
- **Buildings drawn every frame** (`drawerType` `RealtimeOnly`) and **doors** are followed when Weathering knows how
  their class draws: the game's own classes, and classes whose override calls the base method.
- A class that draws entirely by itself is **left alone**: no marks, rather than marks in the wrong place. This is where
  `picture`, `extraPictures` and `RegisterDrawing` come in.

---

## 3. Recipes

### Keep weathering off a building

```xml
<li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
  <exclude>true</exclude>
</li>
```

For things that should never weather: holograms, force fields, effects that happen to be buildings.

### Leave a building out by default

```xml
<li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
  <excludeByDefault>true</excludeByDefault>
</li>
```

For things that would not weather in the world of the game, such as what is alive or tended. The player can put the def
back in the settings ("Buildings that weather"). Weathering uses this for the game's own hives, cocoons and the like.

### Make a building weather faster or slower

```xml
<li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
  <mossFactor>0.5</mossFactor>
  <rustFactor>0</rustFactor>
</li>
```

Each factor multiplies that channel's amount. `0` switches the channel off for this def. Ivy follows `mossFactor`.

A building with no stuff of its own rusts by what it is built from, for example the steel in its cost list. If that
looks wrong on yours, say `<rustFromCost>false</rustFromCost>`.

### Say what your material is

Weathering sorts a stuff by its stuff categories (`Woody`, `Stony`, `Metallic`, `Fabric`, `Leathery`). A material in
those categories needs nothing. Say it yourself when the category is your own, or does not match what the material is:

```xml
<ThingDef ParentName="ResourceBase">
  <defName>MyMod_IronIngot</defName>
  ...
  <modExtensions>
    <li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
      <stuffKind>RustingMetal</stuffKind>
    </li>
  </modExtensions>
</ThingDef>
```

Without the extension only steel rusts. `RustingMetal` makes yours rust as steel does. For something in between:

```xml
<stuffRustFactor>0.4</stuffRustFactor>
```

To make one material take moss, stains or sand dust faster or slower than the rest of its kind:

```xml
<stuffKind>Stone</stuffKind>
<stuffMossFactor>1.5</stuffMossFactor>
<stuffDustFactor>0.5</stuffDustFactor>
```

These multiply the kind's own factors, which the player can still tune.

### Patch the defs of another mod

```xml
<Operation Class="PatchOperationFindMod">
  <mods>
    <li>Some Other Mod</li>
  </mods>
  <match Class="PatchOperationAddModExtension">
    <success>Always</success>
    <xpath>Defs/ThingDef[defName="Other_IronIngot"]</xpath>
    <value>
      <li Class="Weathering.Api.WeatheringExtension">
        <stuffKind>RustingMetal</stuffKind>
      </li>
    </value>
  </match>
</Operation>
```

In your own mod, a patch like this needs Weathering to be active: put it in a folder that `LoadFolders.xml` loads with
`IfModActive="jongsh.weathering"`. Weathering's own patch for Medieval Overhaul
(`1.7/Patches/Weathering_Compat_MedievalOverhaul.xml`) uses the same operations.

### A building drawn every frame that Weathering leaves alone

If your class draws the def's picture at the thing's place the ordinary way (as `Graphic.Draw` does), but Weathering
cannot tell because the class does not call the base method:

```xml
<picture>Plain</picture>
```

If the building gets marks in the wrong place and you would rather have none:

```xml
<picture>None</picture>
```

### A door that draws its whole picture

A door class whose drawing Weathering cannot follow is left alone. If it draws the def's picture as one piece (no
panels), say `Plain`.
If that picture slides while the door opens, say how far it has moved when the door is fully open:

```xml
<li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
  <picture>Plain</picture>
  <openShift>(0, 0, 1)</openShift>
</li>
```

The picture is followed at `DrawPos + openShift × OpenPct`. Without `openShift` the door is followed only while it is
shut.

### A fixed extra picture

For a part your building draws besides its body, at a fixed place:

```xml
<li Class="Weathering.Api.WeatheringExtension" MayRequire="jongsh.weathering">
  <extraPictures>
    <li>
      <texPath>Things/Building/MyMod/Arm</texPath>
      <drawSize>(2, 1)</drawSize>
      <offset>(0.5, 0.04, 0)</offset>
    </li>
  </extraPictures>
</li>
```

The extra picture turns with the building and gets the building's amounts.

### A part that moves

When a part moves in a way XML cannot say, tell Weathering the planes you draw:

```csharp
[StaticConstructorOnStartup]
static class WeatheringSupport
{
    const string Owner = "author.mymod";

    static WeatheringSupport()
    {
        WeatheringApi.RegisterDrawing(Owner, typeof(Building_Crane), Planes);
    }

    static void Planes(Thing thing, List<WeatheringPlane> planes)
    {
        var crane = (Building_Crane)thing;
        planes.Add(new WeatheringPlane
        {
            material = crane.ArmMaterial,
            // The same matrix you pass to Graphics.DrawMesh(MeshPool.plane10, matrix, material, 0).
            matrix = Matrix4x4.TRS(crane.ArmPos, Quaternion.AngleAxis(crane.ArmAngle, Vector3.up), new Vector3(2f, 1f, 1f)),
        });
    }
}
```

- Your function can run every frame for each such building on screen. Keep it short and allocate nothing.
- Add to the list you are given. Do not keep it.
- Add only what Weathering does not follow already. The body of a printed building always is. The body of a building
  drawn every frame is when its class's drawing calls the base method; if it does not, add the body's plane too.

### Read how weathered a building is

```csharp
if (WeatheringApi.IsActive(map))
{
    WeatheringAmounts shown = WeatheringApi.AmountsFor(building);
    bool rusty = shown.rust > 0.5f;
}
```

`AmountsFor` works the answer out on every call. Do not call it for many buildings on every tick. For "how does this
room look", use `AmountsIn(room)`: it is an average, and it remembers each building for the update period.

### Change amounts by something in the game

```csharp
static void Register()
{
    WeatheringApi.RegisterFactor("author.mymod", Shielded);
}

static void Shielded(Thing thing, ref WeatheringAmounts amounts)
{
    var b = thing as Building_Shielded;
    if (b == null || !b.ShieldOn) return;
    amounts.moss *= 0.25f;
    amounts.grime *= 0.25f;
    amounts.dust = 0f;
}

// When the shield switches on or off:
WeatheringApi.Invalidate(building.Map, building.OccupiedRect());
```

- Your function runs for every building Weathering weighs. Return at once for things that are not yours.
- Scale what you are given. A channel that arrives as `0` may be one the player switched off: do not raise it.
- Treat each channel on its own. Soot is weighed separately: in that call only `soot` is set.
- Weathering cannot see what your function reads. When that changes, call `Invalidate` for the area.

### Describe a room to a language model

```csharp
string words = WeatheringApi.DescribeSurroundings(pawn);
// "heavily moss-covered and rust-streaked walls and furniture", or ""
```

Weathering's own RimTalk integration uses exactly this call.

---

## 4. Reference

Namespace `Weathering.Api`, assembly `Weathering`.

### WeatheringExtension, on the def of a building

| Field | Default | Meaning |
|---|---|---|
| `bool exclude` | `false` | No weathering on this def. Goes before everything else. |
| `bool excludeByDefault` | `false` | Left out unless the player puts the def back in the settings. *Since 1.0.3.* |
| `float mossFactor` | `1` | Multiplies the moss amount. Ivy follows it. |
| `float grimeFactor` | `1` | Multiplies the stain amount. |
| `float sootFactor` | `1` | Multiplies the soot amount. |
| `float rustFactor` | `1` | Multiplies the rust amount. |
| `float dustFactor` | `1` | Multiplies the sand dust amount. |
| `bool rustFromCost` | `true` | `false`: a building with no stuff of its own does not rust by what it is built from. |
| `WeatheringPicture picture` | `Auto` | How the picture of a building drawn every frame, or of a door, is followed. |
| `Vector3 openShift` | `(0, 0, 0)` | On a door that draws its whole picture: how far the picture has moved when fully open. |
| `List<WeatheringExtraPicture> extraPictures` | none | Pictures drawn besides the body. |

- A factor below 0 counts as 0. Amounts stop at 1.
- `exclude` and `excludeByDefault` also work on the defs of chunks and corpses, which weather when the player turns on
  the experimental options.
- The player's own list of left-out buildings goes before the def.

`WeatheringPicture`:

| Value | Meaning |
|---|---|
| `Auto` | Weathering decides by its rules. |
| `Plain` | The def's picture is drawn at the thing's place the ordinary way. On a door: the whole picture, no panels. On a printed building whose class overrides `Print`: follow the def's picture, not what was printed. |
| `None` | The picture is not followed: a building drawn every frame, or a door, gets no weathering. It does not switch a printed building off; use `exclude` for that. |

`openShift`:

- In map axes (x, altitude, z). It is not turned with the door.
- Only for a door followed as a whole picture.

`WeatheringExtraPicture`:

| Field | Default | Meaning |
|---|---|---|
| `string texPath` | none | A single texture, as for `Graphic_Single`. |
| `Vector2 drawSize` | `(1, 1)` | Its size in cells. |
| `Vector3 offset` | `(0, 0, 0)` | From the thing's draw position, turned with the thing. |

- Not for walls.
- A picture that cannot be loaded is skipped with one error.

### WeatheringExtension, on the def of a stuff

| Field | Default | Meaning |
|---|---|---|
| `WeatheringMaterial stuffKind` | `Auto` | The kind this material counts as, whatever its stuff categories are. |
| `float stuffRustFactor` | `-1` | `0`: does not rust. `1`: rusts as steel does. Below `0`: not set. |
| `float stuffMossFactor` | `1` | Moss on things made of it, against the rest of its kind. `0` to `2`. *Since 1.0.3.* |
| `float stuffGrimeFactor` | `1` | Stains, likewise. *Since 1.0.3.* |
| `float stuffDustFactor` | `1` | Sand dust, likewise. *Since 1.0.3.* |

How rust is settled:

1. `stuffRustFactor`, when it is 0 or more.
2. Else `stuffKind`: `RustingMetal` rusts as steel, any other kind you name does not.
3. Else steel rusts and nothing else does.

- A material that rusts counts as a rusting metal, and one that does not rust never does, whatever kind was named.
- A building with no stuff follows the materials in its cost list: for each channel, the one that goes furthest.
- The def factors of the building (`mossFactor` ...) multiply after the material.

### WeatheringApi

| Member | Meaning |
|---|---|
| `const int Version` | `1`. |
| `bool IsActive(Map map)` | Weathering is switched on and draws this map. |
| `WeatheringAmounts AmountsFor(Thing thing)` | What a building shows now. |
| `WeatheringAmounts AmountsIn(Room room)` | The average of what the buildings in and around a room show. |
| `string DescribeSurroundings(Pawn pawn)` | The weathering around a pawn as a short English phrase. |
| `bool RegisterFactor(string owner, WeatheringFactor factor)` | A function that changes amounts. |
| `void Invalidate(Map map, CellRect rect)` | Weigh and draw an area afresh. |
| `bool RegisterDrawing(string owner, Type thingClass, WeatheringDrawing drawing)` | A function that tells the planes a class draws. |

```csharp
public struct WeatheringAmounts { public float moss, grime, soot, rust, dust; }
public delegate void WeatheringFactor(Thing thing, ref WeatheringAmounts amounts);

public struct WeatheringPlane { public Material material; public Matrix4x4 matrix; public bool mirrored; }
public delegate void WeatheringDrawing(Thing thing, List<WeatheringPlane> planes);
```

`AmountsFor`:

- For a spawned building that weathers. Anything else answers zeros.
- If the building was weighed on screen in this update period, the answer is what the screen shows where the building
  stands most open: a wall's most open face, a door's more open side.
- If not, it is what the model gives at the building's own cell.
- Either way with the weather that has just passed, and with soot weighed at the building's own cell.
- Not remembered between calls.

`AmountsIn`:

- The buildings inside the room and the walls and doors around it, at most 80.
- `moss` is the larger of moss and ivy for each building. `soot` is always 0.
- The model's values: recent fire, new damage and the weather that has just passed are not in them.
- Each building is worked out the first time it is asked about and remembered for the update period.

`DescribeSurroundings`:

- A proper indoor room: the same buildings as `AmountsIn`. Outdoors, or in a space too open to be a room: the buildings
  within 5 cells of the pawn.
- Up to the two strongest of moss, stains, rust and sand dust. See [Vocabulary](#room-words).
- Empty when nothing reaches 10%. The words are English and are not translated.

`RegisterFactor`:

- Called after the def's factors, in registration order, on the main thread.
- Called only for buildings. Not for floors, bridges, chunks or corpses.
- Values outside 0 to 1 are cut off.

`Invalidate`:

- The buildings in `rect` forget what they showed this period, and the map sections within 5 cells are drawn again over
  the next frames.
- `AmountsIn` and `DescribeSurroundings` keep their remembered values until the next update period.

`RegisterDrawing`:

- For `thingClass` and its subclasses. A building of a registered class that is drawn every frame weathers, also when
  Weathering cannot follow its class's own drawing.
- A plane is the game's unit plane (`MeshPool.plane10`, 1 × 1) placed by `matrix`. `mirrored`: the flipped plane
  (`MeshPool.plane10Flip`). The outline is read from `material.mainTexture`.
- Every plane gets the building's amounts. A plane with a `null` material is skipped.
- Not for walls.

---

## 5. Vocabulary

### Material kinds (`WeatheringMaterial`)

| Value | Meaning |
|---|---|
| `Auto` | Decided by the stuff categories. |
| `Other` | None of the kinds: every channel at the plain speed. |
| `Wood` | Stuff category `Woody`. |
| `Stone` | Stuff category `Stony`. |
| `RustingMetal` | A metal that rusts as steel does. |
| `Metal` | A metal that does not rust. Stuff category `Metallic`, other than steel. |
| `Fabric` | Stuff category `Fabric`. |
| `Leather` | Stuff category `Leathery`. |

### Room words

`DescribeSurroundings` builds its phrase from these and ends it with `walls and furniture`.

| Channel | Word |
|---|---|
| Moss (or ivy) | `moss-covered` |
| Stains | `grimy` |
| Rust | `rust-streaked` |
| Sand dust | `sand-dusted` |

| Average | Said as |
|---|---|
| 10% to 35% | `slightly ...` |
| 35% to 65% | the word alone (`moderately ...` when it stands second, beside a different degree) |
| 65% and up | `heavily ...` |

Two channels of the same degree share one adverb: `slightly moss-covered and grimy walls and furniture`.

---

## 6. Failures, timing and lifetimes

**What happens when my function throws?** That registration is switched off for the session, and Weathering logs an
error with your owner and the full exception. Other mods' registrations keep running.

**I registered a factor and nothing changed.** What is on screen was weighed before. It changes at the next update
period, or when you call `Invalidate`.

**My factor reads something that changes all the time.** Do not call `Invalidate` every tick: it redraws map sections.
Call it when the value changes in a way the player should see.

**Can I switch a registration off?** Not through the API. Keep a flag of your own and return early.

**Are the amounts the same as on screen?** `AmountsFor` is, for a building that has been on screen in this update
period. `AmountsIn` and `DescribeSurroundings` are the model's values and can differ a little after a fire or rain.

**Does anything go into the save?** No. The API saves nothing, and removing your mod or Weathering leaves nothing of
this API behind.

**Ivy.** Ivy is not part of `WeatheringAmounts` in v1: `AmountsFor` does not report it and a factor cannot see it. In
Weathering 1.0.3, buildings draw no ivy while any factor is registered.

**Can I keep what the API gives me?**

| What | How long |
|---|---|
| `WeatheringAmounts` | A plain value. Yours. |
| The `planes` list in your drawing function | Only inside that call. |
| A registration | Until the game closes. |

---

## 7. Compatibility promise

- This document is the contract. Behaviour it does not state may change in any update, also to fix a bug.
- v1 types, members, fields and their meanings never change and never go away.
- Later versions only add: new fields on the extension, new members on `WeatheringApi`, always under new names.
- The numbers Weathering's model produces (how fast moss grows, where the thresholds lie) are not part of the contract.
  They follow the player's settings and can be retuned.
