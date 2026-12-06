# Needs and wellbeing
> What beavers and bots need, decay rates, death timers, ailments and wellbeing bonuses.

## Critical needs (death)
| need | decay | consumption | death if unmet |
|---|---|---|---|
| Hunger | 0.8 per day (one food restores 0.3) | about 2.67 food per beaver per day | about 5 days after being full |
| Thirst | 0.7 per day (one water restores 0.33) | about 2.12 water per beaver per day | about 5.7 days after being full |

Children consume like adults. Easy difficulty multiplies consumption by about 0.4. While unmet, hunger halves work speed and thirst slows movement by 25%; each costs −10 wellbeing.

Bots need no food or water. Folktails bots use about 1.93 biofuel per day; Iron Teeth bots need charging. Bots wear out after about 70 days.

## Population
- **Folktails:** a lodge with a free bed and two or more adults has about an 18.75% chance per day of a kit. The Mini Lodge does not breed. Free beds are the growth throttle.
- **Iron Teeth:** no natural births. A Breeding Pod uses 1 water and 1 berries per day for 5 days per child. Keep at least 3 pods, then beavers/10 + 1.
- Beavers live about 50 days on average; childhood lasts 6 days. Children don't work and move at half speed.
- Game over when every beaver and bot is dead.

## Other needs
- **Sleep:** a house bed. **Shelter:** Folktails cannot reproduce without housing. **Wet fur** and similar comfort needs: from attractions.
- **Injury:** the beaver seeks a medical bed. **Contamination:** cured by an antidote (Folktails) or a decontamination pod (Iron Teeth). Contaminated beavers move 70% slower and won't work.

## Wellbeing
- The sum of satisfied needs, food variety, decorations, attractions and monuments.
- Work speed +20% at 5 wellbeing, +40% at 10, … +100% at 25. Lifespan and movement bonuses also rise with wellbeing.
- Reaching wellbeing 15 with Folktails unlocks Iron Teeth.
- More food types and drinks raise wellbeing, so diversify once survival is secure.
- Query: `wellbeing`, `characters.list?filter=critical`.
