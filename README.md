# Weathering

![Weathering Preview](https://i.imgur.com/P1SOwEi.gif)

**Have you ever wondered why ruins are so... clean?**

I mean, their former owners have already turned into bones, but the furniture?

> 'Tis but a scratch!

Still perfectly fine to eat at their table, apparently.

**Well, I don't think so!**

Instead of letting ruins remain pristine forever, I thought it'd be nice to give buildings and furniture some actual *weathering.* (Now the food poisoning makes sense.)

And why stop at ruins? Your colony deserves some weathering too! (ofc, you'll have to clean it too.)

**Weathering** makes buildings gradually show their age. Walls, floors, furniture, doors, turrets, bridges, and more slowly accumulate signs of wear as time passes.

And the best part? **It's purely visual by default. No ticking buildings. Hurray!!!**

![Weathering Effects](https://i.imgur.com/YVRJJYx.gif)

## What does it do?

- **Moss:** Old buildings gradually turn green, especially outdoors.
- **Rust:** Metal buildings start showing their age. Rain makes it even more noticeable!
- **Stains:** Walls, floors, and furniture accumulate marks over time.
- **Soot:** Campfires, torches, stoves, generators, and fires leave black marks on nearby buildings.
- **Sand dust:** Living in a dry biome? Sand accumulates instead of moss.

Not everything weathers the same way!

Wood gathers moss and stains more easily, steel rusts, and buildings under a roof are better protected from the elements.

Your surroundings matter too. Rain temporarily makes rust more visible, and sandstorms leave dust behind.

Ancient ruins are already heavily weathered, while other factions' inhabited settlements are assumed to receive at least some maintenance. (Apparently, someone there actually does their cleaning.)

By default, one quadrum (15 days) is the base weathering period. You can adjust the speed and intensity in the mod settings.

## Can I clean it?

**Of course! What did you think your janitors were for?**

Use the **Restore Appearance** designation in the Orders tab or the button on a selected building to have your colonists remove weathering. This also works on bridges.

Weathering will gradually return over time.

## Does it affect gameplay?

**Not by default!**

If you want a little more immersion, you can enable optional gameplay effects at a small performance cost.

- Reduced work speed on rusty workbenches.
- Reduced opening speed on rusty doors.
- Reduced beauty and cleanliness on weathered buildings.

Each effect can be enabled and adjusted individually.

## Customization

Adjust weathering speed, maximum accumulation, amount, density, saturation, update interval, and material-specific factors.

Each type of weathering can be customized or disabled individually.

## Performance

**No, I'm not ticking every single building on your map. (and mine too)**

Weathering relies on rendering and caching, with no tick-based weathering calculations.

Measured in vanilla RimWorld on a colony with around 17,000 buildings: approximately 0.04–0.09 ms per frame when nothing changes.

Weathering on furniture and doors is hidden when zoomed far out, while walls, floors, and bridges remain visible. This behavior is customizable.

**Important:** Your results may vary depending on your hardware and mod setup.

## Can I add it to an existing save?

**Yes,** Your old colony can finally look like an old colony.

## Can I remove it from an existing save?

**Yes, you can!**

You may see a few one-time errors related to appearance restoration data, but your save should continue working normally.

## Compatibility

**RimWorld 1.7 only. No Harmony required!**

Works with or without DLC. (Most) modded buildings and materials are supported automatically.

- **Medieval Overhaul** - Supports its materials, including iron, raw wood, and bone.
- **RimTalk** - Colonists can notice and talk about how weathered their surroundings are. (Yes, they can complain about your dirty colony now.) This integration can be disabled.
- **Combat Extended** - Sire! They're asking again!

  His body is now covered in moss. (how tragic)

  Yes. It's compatible.

## Known Issues

Buildings with custom rendering methods or additional graphic layers may receive partial or no weathering.

## For Mod Developers

Weathering provides a Def extension and a public API for customizing rendering, weathering rates, and exclusions.

See [API.md](API.md).

Using the public API and its example code in your own mod needs no permission.

## License

**All rights reserved** from version 1.0.3. See [LICENSE](LICENSE).

The source in this repository is published for reference. It is not open source.

| | |
|---|---|
| Downloading and playing for free | Allowed |
| Using the public API | Allowed |
| Using the API example code | Allowed |
| Making standalone translation mods | Allowed |
| Reusing the core code or assets | Prior permission required |
| Redistributing modified versions | Prior permission required |
| Porting the code into other projects | Prior permission required |
| Versions up to 1.0.2 | Stay under the MIT License |

To ask for permission, open a GitHub Issue or reach me on the [Discord server](https://discord.gg/QHaDKkksJ3).

## AI Assistance Disclosure

The original concept, design, and architecture are my own. AI tools were used to assist with coding and implementation. Every release is personally reviewed, tested, and debugged by me before publication. (I've been using this mod in my own 15-year-old colony for about two weeks now.)

Preview and images are 100% humanslop by me. (again)

## Bug Reports & Feedback

**If you encounter a bug or incompatibility, please report it through GitHub Issue or our [Discord server](https://discord.gg/QHaDKkksJ3).**

Please include your logs, a description of the issue, and screenshots if applicable.

**Issues not reported through the methods above may not receive quick support.**

## Support My Work

If you enjoy Weathering and would like to support my modding projects, you can buy me a coffee!

[Support me on Ko-fi](https://ko-fi.com/jongsh)

Thank you for your support! ❤️

## My Other Mods

https://steamcommunity.com/sharedfiles/filedetails/?id=3845643655
