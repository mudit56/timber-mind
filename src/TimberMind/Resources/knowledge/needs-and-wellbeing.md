# Needs and wellbeing
> What beavers and bots need, decay rates, death timers, ailments and wellbeing bonuses.

## Critical needs (death)
| need | decay | consumption | death if unmet |
|---|---|---|---|
| Hunger | 80 points per day (range -300..100) | about 2.67 food per beaver per day | about 5 days after being full |
| Thirst | 70 points per day | about 2.13 water per beaver per day | about 5.7 days after being full |
Children consume too. Bots need no food or water but use biofuel or energy (decays about 58 per day).

## Other needs
- **Sleep:** a house bed. **Shelter:** Folktails cannot reproduce without housing. **Wet fur** and similar comfort needs: from attractions.
- **Injury:** the beaver seeks a medical bed. **Contamination:** cured by an antidote (Folktails) or a decontamination pod (Iron Teeth). Contaminated beavers move 70% slower and won't work.

## Wellbeing
- The sum of satisfied needs, food variety, decorations, attractions and monuments.
- Work-speed bonus about +20% per 5 wellbeing points (tiered), and longer lives.
- Reaching wellbeing 15 with Folktails unlocks Iron Teeth.
- More food types and drinks raise wellbeing, so diversify once survival is secure.
- Query: `wellbeing`, `characters.list?filter=critical`.
