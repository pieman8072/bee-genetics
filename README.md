# Bee Genetics

Bee breeding with real genetics for Vintage Story, plus a set of powered gene machines. Inspired by the Minecraft
mod Gendustry and the Forestry bees it builds on. Nothing is copied from either: the code, models and textures are
all new.

## Catching bees
Craft a **bee scoop** (four flax fibres and a stick) and right-click a wild beehive or a populated skep. You get a
**princess** and two **drones**. Which species depends on where you are:

- cold places: **Tundra**
- hot places: **Arid**
- everywhere else: **Forest** or **Meadow**

A wild hive is used up; a skep is left empty, ready for a new swarm. With the scoop in your hand skeps stay where they
are; use an empty hand or any other item to pick one up.

## Breeding in the apiary
Put a princess and a drone in an **apiary** (planks and a honeycomb). They mate into a **queen**. Every few game
hours the queen makes her species' products (honeycomb, beeswax, resin, royal jelly...), as long as the temperature
suits her. When her life is over she leaves a new princess and some drones.

Every bee has two copies of five genes: **species, speed, lifespan, fertility** and **temperature tolerance**. The
dominant copy is the one that shows; the hidden one can still be passed on. Each young bee gets one copy of every gene
from each parent. Hold a bee to read its genes.

### Mutations
When two species that can mutate breed, some of the young become a new species:

| Parents | Result |
|---|---|
| Forest + Meadow, Forest + Tundra, Meadow + Arid | Common |
| any wild species + Common | Cultivated |
| Common + Cultivated | Noble or Diligent |
| Cultivated + Diligent | Industrious |
| Noble + Industrious | Imperial |
| Imperial + Industrious | Temporal (rare) |

Noble and Imperial bees make **royal jelly**, Diligent and Industrious bees extra **beeswax**, and Temporal bees
sometimes a **rusty gear**.

## Gene machines
All machines run on **mechanical power** from a vertical axle above or below, like the quern. Power goes straight through
a machine, so you can stack them; each one needs its own share of it. Build them from a **machine casing** (eight iron
ingots and a rusty gear).

- **Industrial apiary**: a faster, powered apiary with four upgrade slots. The faster it is turned, the faster the queens
  work: about twice as fast as in a wooden apiary on one good windmill.
  - *Production*: +25% products each (up to 8).
  - *Lifespan*: queens live 25% fewer cycles, so generations come faster (up to 4).
  - *Mutation*: +50% mutation chance each (up to 4).
  - *Climate*: 10 °C more heat or cold tolerance each (up to 4).
  - *Automation*: each new princess (and a drone) goes straight back in, so breeding never stops.
- **Mutatron**: a princess, a drone and **mutagen** become a queen of the species the pair can mutate into.
  Mutagen is made from clear quartz, honeycomb and resin.
- **Genetic sampler**: copies one random gene of a bee onto a **blank gene sample**. The bee is used up.
- **Gene template**: craft a template with gene samples to collect genes on it.
- **Genetic imprinter**: writes a sample's or template's genes into both copies of a bee's genes. The sample or
  template is kept.
- **Genetic replicator**: grows a new drone from a template that has a species gene, plus mutagen. Add royal jelly to
  get a princess instead.

Everything is in the **Bee Genetics** creative tab, and the handbook page of any bee item explains the whole system.

## Server settings
`ModConfig/beegenetics.json`: cycle length, industrial apiary speed, production and mutation multipliers, upgrade
strengths, machine job times and the minimum power speed.

## Installing
Drop the zip, still zipped, into the `Mods` folder on the server and on every client. Needs Vintage Story 1.22 or
newer.
