# 06 Economy, items, housing and wardrobe

Source data: `Items.json`, `Houses.json`, `Balance.json`. Code: `Sim/Simulation.Economy.cs`; care commands in
`Sim/Simulation.Autonomy.cs`.

| ID | Requirement |
| --- | --- |
| ECON-01 | A new game shall start with `Balance.startingCoins` (150) coins. |
| ECON-02 | When the player buys an item, coins shall drop by its price and the item shall be added to the inventory. If coins are short, the wallet is in debt, or a unique item (house, furniture, clothing) is already owned, then the purchase shall be rejected with a reason. |
| ECON-03 | Selling shall remove one unit and return floor(40% of its price per unit). For consumable packs, the pack price is divided by the number of uses. Starter items, placed furniture, the active house and equipped clothing shall not be sold. |
| ECON-04 | On the first session of each local calendar day after the last claimed date, the player shall receive 30 coins. On the 7th consecutive day they also get a 50-coin bonus, and the streak resets. A missed day resets the streak to 1. |
| ECON-05 | Work shall be allowed for an Adult or Elder that is not ill, has energy 40 or more, and has not worked this pet day. A shift lasts 2 pet hours, pays 60 coins when it ends, and drops fun at 1.5 times the awake rate. |
| ECON-06 | While coins are negative, income shall repay the debt first. |
| ITEM-01 | Items shall belong to one category: Food, Snack, Drink, Medicine, Hygiene, Toy, Furniture, House or Clothing. |
| ITEM-02 | Feeding shall consume one food and add its hunger and weight values. A liked food gives "Favourite food" (+12, 3 h). A disliked food gives "Yuck" (−6, 2 h), and a Picky pet refuses it. |
| ITEM-03 | A drink shall consume one item and apply its thirst value and extra effects. |
| ITEM-04 | Filling the food bowl shall move food from the inventory into the bowl, up to its capacity. Filling water shall be free and fill the water bowl to capacity. |
| ITEM-05 | Placing furniture shall need a free slot in the active house. Bowls, water bowls and the litter tray replace the one placed in their role and carry the stock over. The water bowl and litter tray use no slot. |
| ITEM-06 | Moving to an owned house shall make it active. Furniture over the new slot count returns to the inventory, newest first. |
| ITEM-07 | Clothing shall equip into its slot (head, face, neck or body). Equipping an item for the first time gives "New look" (+6, 6 h). Warm, rain and heat tags shall add comfort under the matching weather. |
| ITEM-08 | A bath shall need Soap or Flea Shampoo, which loses one use. It sets hygiene to 100. Flea Shampoo also cures Flea Itch. |
| ITEM-09 | Cleaning shall remove all mess. |

## Acceptance

- Buying with too few coins leaves coins and inventory unchanged.
- Daily allowance over 8 consecutive days pays 8 × 30 + 50.
