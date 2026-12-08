# Bee Genetics: notes for future sessions

Mod workflow, CI, releases: see the project doc `claude/mod-workflow.md`. This repo copies hydroponics' tools and
build.yml (push with `[release]` in the commit message to publish a release).

Inspired by Gendustry (Minecraft, on top of Forestry bees). Vanilla Vintage Story bees have no genes, so the mod
brings its own genetics, apiary and the Gendustry-style machines.

## Layout
- `src/Genetics/Genome.cs`: chromosomes (Species, Speed, Lifespan, Fertility, Tolerance), allele tables, dominance,
  `Genome` (A/B allele arrays, save to a TreeAttribute, `Cross` with mutations).
- `src/Genetics/BeeSpecies.cs`: species table (defaults, preferred temperature, products, item colour) and mutations.
  **Keep in step with `tools/gen_assets.py` `SPECIES`** (the self-test checks every species has its three items).
- `src/Items/`: `ItemBee` (`bee-{type}-{species}`; genome in attribute "genome", queens also "mate" and "age"; the
  code's species is always the active species: `ItemBee.WithGenome` swaps the item), `ItemGeneSample`
  (`genesample-{blank|filled}`, attributes "chromosome"/"allele"), `ItemGeneTemplate` (tree "genes"; template + sample
  crafting merges via `OnCreatedByCrafting`), `ItemBeeScoop` (catches from `BlockBeehive` or a populated `BlockSkep`).
- `src/Machines/`: `BlockEntityBeeMachine : BlockEntityOpenableContainer` (filtered slots, output slots, status/progress
  synced in the tree, one `GuiDialogBeeMachine` for all), `BlockEntityJobMachine` (timed jobs via `RunJob`), apiaries
  (game-hour based cycles, catch-up capped at 72 h), and the four gene machines.
- Powered blocks are `BlockBeeMachine : BlockMPBase` with the vanilla `MPConsumer` BE behaviour, connecting up/down only
  (copied from vanilla `BlockQuern`). Speed = `BEBehaviorMPConsumer.TrueSpeed`.

## Testing
- `src/SelfTest.cs`: registries, lang, recipes, genetics maths (dominance, crossing, mutation rates with a seeded
  Random), items, scoop target detection on vanilla skeps/hives, and every machine placed in the world and driven
  through `Step` / `ProcessNow` / `TickForTest`.
- Not testable in CI: dialogs, right-clicks, actual mechanical power from an axle, models and textures.
- Vanilla game code for 1.22.7: the `anegostudios` repos' `master` history has "Updated to Version 1.22.7" commits
  (the `stable` branch is old, 1.20). `git clone --filter=blob:none` then check out that commit.
