# Changelog

All notable changes to Bee Genetics are listed here (newest first).

## [1.0.1] - 2026-12-27
### Fixed
- **Powered machines stand still and look like themselves.** They no longer tumble while the axle turns or show another machine's front. This also removes a likely game crash when breaking one.
- **The bee scoop works on skeps.** Right-clicking a skep with it no longer puts the skep in your bag slot. To pick a skep up, use an empty hand or any other item.
- **The industrial apiary is now always faster than a wooden one while it has power:** about twice as fast on one good windmill. It used to be slower. Your settings file still works.
- **Machines can be stacked.** Power goes straight through a machine to the next one above or below, and stays on after you come back to it. Each machine in a stack needs its own share of the power.
- The industrial apiary now catches up on the time nobody was near it, like the wooden one, at the speed it ran at when you left.
- **A new princess no longer ends up on the ground when the apiary is nearly full.** Apiaries now wait until there is room for everything the queen's next cycle can make, also while catching up. When her life is over, that means a free slot for the princess and each drone.
- A typing mistake in `ModConfig/beegenetics.json` no longer makes the mod overwrite the whole file with the defaults.

## [1.0.0] - 2026-12-09
### Added
- **Bees with genes.** Princesses, drones and queens of 11 species, each carrying two copies of five genes: species, speed, lifespan, fertility and temperature tolerance. Hold a bee to read its genes.
- **Bee scoop.** Right-click a wild beehive or a populated skep to catch a princess and two drones. Cold places give Tundra bees, hot places Arid, elsewhere Forest or Meadow.
- **Apiary.** A princess and a drone mate into a queen who makes honeycomb and other products while the temperature suits her, then leaves a new princess and drones that mix both parents' genes. Breeding the right species together can mutate the young into new species, all the way up to the rare Temporal bee.
- **Industrial apiary.** A faster apiary run by mechanical power, with production, lifespan, mutation, climate and automation upgrades.
- **Mutatron.** Forces a mutation: a princess, a drone and mutagen become a queen of the new species.
- **Genetic sampler, gene samples and gene templates.** Copy single genes off bees and collect them on a template.
- **Genetic imprinter.** Writes a sample's or template's genes into a bee.
- **Genetic replicator.** Grows new drones (or princesses, with royal jelly) from a gene template.
- New products: mutagen and royal jelly. Everything is in its own **Bee Genetics** creative tab, with a handbook guide.
- Server settings in `ModConfig/beegenetics.json`.
