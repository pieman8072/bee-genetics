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
- Powered blocks are `BlockBeeMachine : BlockMPBase` (from vanilla `BlockQuern`), connecting up/down only, with our
  `BEBehaviorBeeMachine : BEBehaviorMPConsumer` (`beegenetics.MPMachine`). **Don't go back to plain `MPConsumer`:** without
  a `mechPartShape` it draws the whole block as a turning part and rewrites `Block.Shape.Base` of the block type
  (`shapes/...json`), after which the client can't find the shape for the block's normal model. Ours has no turning part
  and lets power through, so machines stack. Speed = `TrueSpeed`; one 5-sail windmill gives one machine at most 0.44.
- Industrial apiary rate = 1 + speed x `IndustrialApiarySpeed` while powered. Its last rate is saved (`lastRate`) for
  the catch-up: networks always start from standstill when loaded, so the first tick can't use the current speed.
- `Step` only runs a cycle if `HasRoomForCycle()` (worst case: no two of the young stack).
- The game asks the block before the held item, and `BlockSkep` takes every right-click: `PatchSkepInteract` (Harmony)
  lets the scoop have it.

## Testing
- `src/SelfTest.cs`: registries, lang, recipes, genetics maths (dominance, crossing, mutation rates with a seeded
  Random), items, scoop target detection on vanilla skeps/hives, the skep patch (with a stand-in player), and every
  machine placed in the world and driven through `Step` / `ProcessNow` / `TickForTest`. `TestPower` builds a stack of
  machines under a real gear and creative rotor.
- Not testable in CI: dialogs, other right-clicks, how the machines look in the world.
- Vanilla game code for 1.22.7: the `anegostudios` repos' `master` history has "Updated to Version 1.22.7" commits
  (the `stable` branch is old, 1.20). `git clone --filter=blob:none` then check out that commit.
