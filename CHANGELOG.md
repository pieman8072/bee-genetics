# Changelog

All notable changes to Bee Genetics are listed here (newest first).

## [1.0.1] - 2026-12-26
### Fixed
- **A new princess no longer ends up on the ground when the apiary is nearly full.** She takes the last free slot before the old queen's final products do.
- An apiary that fills up while catching up (after nobody was near it) now waits, instead of throwing the rest on the ground.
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
