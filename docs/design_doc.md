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
* [ ] Spikes / Lava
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

* [ ] Determine action space
* [ ] Implement action taking

### Observations

* [ ] Determine Observation space
    * Local map?
    * Graph information of nearby enemies?
    * Pointer to goal?
    * Navigation Mesh?

### RL Algorithm

* [ ] Start with PPO off the shelf?
