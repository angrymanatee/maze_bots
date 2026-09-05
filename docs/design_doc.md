# Design Doc

Let’s design a simple game that we can build an RL agent for.

## High Level Description & Choices

* PvE for now so I only need to train one agent
    * Eventually have PvP in that it’s a race?
* Player moves through an obstacle course filled with traps and simple enemies.
* Player has a basic attack in front of it to clear obstacles and battle enemies.
* Player must get to goal within a time limit.

## Game

### Player Character

The player has a set of actions they can do.

* [X] Move
    * Full speed while not in cooldown, some fraction while in cooldown
* [X] Melee attack
    * Has cooldown
* [X] Ranged attack
    * Has cooldown and ammo

### Enemies

* [ ] Base Enemy
* [ ] Booper
    * Walks directly towards hero and attacks
* [ ] DamnBats
    * Brownian motion

### Traps & Terrain

* [X] Goal area
    * Where player is trying to go
* [ ] Walls
    * Impassable terrain
* [X] Spikes
    * Damages anyone standing on it, repeatedly while they stay
* [ ] Lava
    * Damages anyone on it
* [ ] Pit
    * Player falls into pit, gets respawned at a pit respawn location

### Game System

* [X] Camera
* [x] Goal achieve signal routing
* [ ] Points based on timer
* [ ] RL Integration

## Reinforcement Learning

### Actions

* [x] Determine action space
* [x] Implement action taking

Action space is body-frame: `movement` (forward, strafe) + `rotation`, replacing the old
world-frame `direction`. `Player` now has a rate-limited turn actuator, making heading an
observable/actionable state rather than a `LookAt` side-effect of the movement command.

### Observations

* [x] Determine Observation space

Observation space is body-frame: a ray fan (16 rays × `{world, enemy, trap}` class channels; the
`enemy` channel is always zero since no enemies exist yet, and the `trap` channel reads zero on any
map that places no trap — which is every map so far, though `SpikeTrap` now exists to place) plus a
body-frame goal bearing (cos, sin, log-range). Both are egocentric/rotation-equivariant rather than
absolute world-frame poses. Enemy graph observations were deferred (no enemies exist yet); a
nav-mesh/BEV-occupancy-grid approach was considered and rejected. See
`docs/superpowers/specs/2026-08-22-local-world-sensor-design.md` for full rationale.

### RL Algorithm

* [ ] Start with PPO off the shelf?
