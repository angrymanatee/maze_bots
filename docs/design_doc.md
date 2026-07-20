# Design Doc

Let’s design a simple game that we can build an RL agent for.

## High Level Description & Choices

* PvE for now so I only need to train one agent
    * Eventually have PvP in that it’s a race?
* Player moves through an obstacle course filled with traps and simple enemies.
* Player has a basic attack in front of it to clear obstacles and battle enemies.
    * Melee or Ranged? Both?
* Player must get to goal within a time limit.

## Player Character

The player has a set of actions they can do.

* Move
    * Full speed while not in cooldown, some fraction while in cooldown
* Melee attack
    * Has cooldown
* Ranged attack
    * Has cooldown and ammo

## Enemies

* Booper
    * Walks directly towards hero and attacks
* DamnBats
    * Brownian motion

## Traps & Terrain

* Goal area
    * Where player is trying to go
* Walls
    * Impassable terrain
* Spikes / Lava
    * Damages anyone on it
* Pit
    * Player falls into pit, gets respawned at a pit respawn location

