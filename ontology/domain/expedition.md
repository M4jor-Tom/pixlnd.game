# Cooperative expedition play profile

Cooperative expedition play is a third-person **3-D voxel action RPG** in the
[selected hybrid](1_Scope.md), not a separate ruleset, wave arena or disposable run.
The [initial encounter families](encounter-contracts.md) do not define a final hybrid
content limit.

## Player journey

- Create a portable hero from the playable race/class catalog, starting with that
  class's first specialization and the configured starter equipment and potions.
  Names and appearance follow [player-character](3_Classes.md#player-character).
- Start a saved world, host it for friends, or join a dedicated world by IP/DNS.
  Solo play uses the same authoritative rules as cooperative play; it is not a
  separate progression mode. Party capacity follows [multiplayer-mode](3_Classes.md#multiplayer-mode).
- Begin in the origin village. Recover and set respawn at the inn, inspect supplies,
  buy/sell equipment, and spend earned skill points or respec at the trainer.
- Explore the seeded landscape on foot, with camera-relative movement, sprint,
  variable-height jumping and swimming. Basic climbing retains its existing ungated
  eligibility; advanced traversal remains subject to [training and equipment](3_Classes.md#skill-tree-a).
  The world boundary and its overview retain their [existing policy](3_Classes.md#world).
- Find the ruins, daily skeleton camp and four supplier rescues through exploration
  and optional terrain-following leading objects. Their geography, populations,
  bosses, warnings, rubble, traps and furnishing contents follow the encounter
  contracts; presentation does not replace collision or damage behavior.
- Fight together using class-appropriate weapons, specials, unlocked class skills,
  dodge and eligible block. Enemies choose targets independently under the
  [threat/pack/return rules](3_Classes.md#ai-behavior). Death and respawn retain
  possessions and XP; another player's death does not reset surviving teammates.
- Collect shared ground rewards, gain kill XP, level up, equip newly eligible gear
  and invest skill points. Clear camps and free captives to improve that world's
  supplier stock. Ordinary loot is not copied per player; persistent issuance
  prevents a reconnect or restart from duplicating a reward.
- Return to the village or continue exploring. Disconnect, restart and rejoin without
  replacing the world, losing progression or weakening equipment on travel.
  Daily renewal, occupied-site deferral and no offline advancement follow
  [game-clock](3_Classes.md#game-clock), not a new expedition reset rule.

## Cooperative continuity

Each connected player controls their own hero; they can separate, meet again, join
late and reconnect. Everyone observes the same enemy deaths, remaining shop stock,
clock and completed rescues. Portable progress and per-world position/respawn/knowledge
retain the distinct ownership in [save-data](3_Classes.md#save-data). A joining client
requests actions rather than assigning money, positions, hits or rewards.

## Content boundary

The [initial six-site contract](encounter-contracts.md) retains its distinct families,
repeatability and permanent-source exclusion; it does not replace broader approved
hybrid content. Historical A/S alternatives and X/Ω references do not become playable
merely because their models are generated. Regional equipment weakening remains
permanently excluded. Implementation acceptance and remaining-system coverage belong
to the [restart plan](../../docs/csharp-restart-plan.md#hybrid-coverage), not this play profile.

## Restart runtime selections

These are selected restart behavior, not claims about the historical engine.

- Healing potions channel for `design.consumables.potion-channel-s` (2 seconds), permit
  movement, and deliver nominal item healing linearly over that duration. Healing food
  uses `food-channel-s` (15 seconds), requires remaining still and cancels on movement.
  Consume one item on acceptance; cancelling never refunds it. Repeated use cancels the
  previous channel and consumes another item. An accepted attack, class skill or dodge, stun, death,
  disconnect or explicit cancellation ends the channel without undoing healing already
  received. Clamp healing to current missing HP; no resurrection or power penalty is added.
  Transient channels are not portable and do not advance offline.
- Restart rolled gear uses the existing generated `SavedItem.Modifier` as its unsigned
  32-bit modifier seed and `SavedItem.MinusModifier` as its unsigned 32-bit attribute seed.
  This is an explicit restart mapping of the stored fields, not a legacy ItemData ABI claim.
  Generate both seeds once with the item and persist them unchanged. Derive normalized roll
  `r = (((attributes << 16) + modifier) mod 21) / 20` using exact integers. Existing item
  crit, haste and regeneration formulas/material bonuses consume this same roll; equipped
  HP retains its fixed, roll-independent hybrid formula. Reload recalculates from those
  stored seeds, never rerolls them. Regional weakening remains excluded.

- Restart kill XP credits the finishing attacker (a DOT tick retains its original source);
  shared ground rewards are still single world-owned drops, not per-player copies.
- Restart distant-enemy status lifetimes/tick schedules pause outside the simulation
  radius alongside boss-special timers. Threat decay and taunt expiry retain their
  elapsed-running-time rules. Reactivation does not burst delayed DOT ticks.
