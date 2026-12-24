# Hearthling: Game Design Document

Version 1.0. Status: functional prototype with placeholder art. Art and audio come later.

## 1. Vision

Hearthling is a modern virtual-pet game. The player raises one original creature from a hatching egg to
old age and death. The pet lives in real time, has its own personality, and acts on its own like a Sims
character. It does not fully look after itself, though: it cannot buy food, cure itself or clean its house.
The game rewards steady, attentive care and forgives a busy life. Dying early is possible but hard. Dying
of old age is the natural end. Each life is remembered, and the next egg starts a new generation.

Pillars:

1. **A life, not a loop.** Every pet has a beginning, an arc and an end, and the player's care shapes all three.
2. **A personality, not a stat block.** Traits change what the pet wants, what it likes and how it behaves
   when left alone.
3. **Autonomy with limits.** The pet acts on its needs using what the player provides. The player's job is
   to provide, guide and heal.
4. **Fair real time.** The game never punishes a night's sleep or a work day. Danger builds slowly and is
   always announced.
5. **Earned comfort.** Coins come from play. Medicine, food, homes and clothes cost coins, so a sick pet
   gives the player a reason to play.

Genre: real-time virtual pet and life simulation. Platform: Windows desktop through Lion, with a layout
that also fits a portrait phone screen later. Session pattern: three to six check-ins a day of one to ten
minutes each, plus optional minigame sessions.

## 2. The pet

### 2.1 Creation

A new game, or a new generation, starts on the creation screen. The player chooses:

| Choice | Options |
| --- | --- |
| Species | Five original species (2.2). Each has its own baseline needs, lifespan, foods and look. |
| Name | 1 to 12 letters, digits and spaces. Typed on the keyboard, with a random-name button. |
| Appearance | Coat colour (8), pattern (none, spots, stripes, patches), eye colour (6) and build (small, medium, large). |
| Personality | Up to three traits (2.3). Opposing traits exclude each other. |

The egg hatches about 15 minutes later. At hatching the pet gets two liked foods and one disliked food,
drawn from its species and traits.

### 2.2 Species

All species are original designs.

| Species | Concept | Baseline differences | Natural lifespan |
| --- | --- | --- | --- |
| Puffkin | Round cloud-furred mammal | Balanced in every need | 28 days |
| Snoutling | Stocky piglet with a shell-like back | Hunger ×1.2, hygiene ×1.2, disease risk ×0.8 | 30 days |
| Glimmoth | Soft moth that glows faintly at night | Energy ×0.85, comfort ×1.2, disease risk ×1.2 | 24 days |
| Burrowbun | Long-eared digger | Fun ×1.2, social ×1.15, bladder ×1.1 | 26 days |
| Emberkit | Tiny warm-blooded dragon-cat | Thirst ×1.3, cold-weather comfort ×0.5 penalty, disease risk ×0.9 | 34 days |

The multipliers scale how fast a need drops. Lifespans are at Normal pace (5.1).

### 2.3 Personality

The player picks up to three of twelve traits. Each trait changes decay rates, autonomy preferences,
food likes, refusals and moodlets. Opposing pairs cannot both be chosen.

| Trait | Opposes | Effect |
| --- | --- | --- |
| Playful | Lazy | Fun ×1.3. Prefers toys. Earns 20% more fun from play. |
| Lazy | Active | Energy ×0.8. Prefers resting. Refuses play more often when tired. |
| Active | Lazy | Energy ×1.2, fun ×1.1. Prefers active play. Keeps weight off. |
| Glutton | Picky | Hunger ×1.25. Eats snacks without being asked. Gains weight easily. |
| Picky | Glutton | Refuses disliked food. Gets a big moodlet from liked food. |
| Neat | Sloppy | Hygiene ×0.8. Grooms itself. Gets a bad moodlet when dirty or when the house is messy. |
| Sloppy | Neat | Hygiene ×1.3. Ignores mess. Never grooms itself. |
| Social | Loner | Social ×1.4. Seeks the player's attention. |
| Loner | Social | Social ×0.5. Sometimes refuses cuddles. |
| Brave | Timid | Disease risk ×0.85. No fear moodlet at the vet. |
| Timid | Brave | Comfort ×1.2. Gets a fear moodlet from the vet and from storms. |
| Sensitive | none | Every moodlet is 50% stronger, good or bad. |

### 2.4 Needs

Eight needs run from 0 (desperate) to 100 (satisfied). Each drops at a base rate per real hour, scaled
by species, traits, life stage and current activity.

| Need | Base drop per hour | Refilled by | At 0 |
| --- | --- | --- | --- |
| Hunger | 9 | Food from the bowl or the player | Health drops 5 per hour (starving) |
| Thirst | 12 | Water bowl, drinks | Health drops 5 per hour (dehydrated) |
| Energy | 6 awake; recovers 14 asleep | Sleep, naps | The pet falls asleep where it stands |
| Hygiene | 4 | Bath (player), grooming (Neat pets) | Disease risk ×3 |
| Bladder | 10 | Litter tray (autonomous) | Accident: mess in the house, hygiene −20 |
| Fun | 8 | Toys, minigames, play | Gloom risk |
| Social | 5 | Petting, talking, play with the player | Gloom risk |
| Comfort | Moves toward the home's comfort level | Bed, furniture, house, clothes, weather | Mood penalty |

Babies need food and attention faster (×1.3 hunger and social). Elders tire faster (energy ×1.2).

### 2.5 Mood and moodlets

Mood (0 to 100) is the weighted average of the needs, plus active moodlets, minus illness. It is shown
as one of five faces: Elated, Happy, Fine, Sad, Miserable. Moodlets are temporary, named modifiers in the
Sims style, for example "Favourite food" +12 for 3 hours or "Dirty fur" −8 while hygiene is under 25.
The status screen lists active moodlets with their remaining time.

Mood controls behaviour. A miserable pet refuses more commands, plays less and recovers more slowly.

### 2.6 Health, weight and illness

Health (0 to 100) is separate from mood. It recovers by 2 per hour while every need is above 30 and the
pet is not ill. It drops while a need is at 0, while an illness is severe and while the pet is obese.

Weight drifts with food eaten against energy spent. Overweight pets tire faster. Obese pets lose health
slowly and fall ill more often. Underweight pets recover health at half speed.

Illness can start once per hour, with a chance built from a small base rate times risk factors:

| Risk factor | Multiplier |
| --- | --- |
| Hygiene under 30 | ×3 |
| Hunger under 20 | ×2 |
| Mess in the house | ×2 |
| Energy under 15 | ×1.5 |
| Comfort under 30 | ×1.5 |
| Elder stage | ×1.5 |
| Obese | ×1.5 |
| Vaccinated (10 days) | ×0.5 |
| Species and traits | as listed |

| Illness | Usual cause | Symptoms | Cure |
| --- | --- | --- | --- |
| Sniffles | Cold weather, tiredness | Energy ×1.3 | Rest heals it when mild. Cough Syrup. Becomes Fever if it is left too long. |
| Tummy Bug | Mess, overeating, spoiled food | Hunger ×0.5, bladder ×1.8 | Tummy Tonic |
| Flea Itch | Low hygiene | Hygiene ×1.5, comfort −20 | Bath with Flea Shampoo |
| Fever | Sniffles left untreated | Energy ×1.6, thirst ×1.5 | Fever Reducer |
| Sprain | Play while exhausted | Refuses play | Bandage, then rest |
| Gloom | Low fun and social for a long time | Mood −25, fun ×1.4 | Attention and play bring it down. Mood Tea speeds it up. |

Severity runs from 0 to 100. It grows each hour an illness goes untreated and falls when the pet rests
or is treated. Above 50, the illness drains health. Mild Sniffles and Gloom can heal on their own.
Everything else needs medicine or the vet. The vet diagnoses for free, treats any illness for a fee, and
sells vaccines and checkups.

### 2.7 Death

Natural death is the normal end. At hatching the pet gets a hidden lifespan from its species. Care moves
it by up to 20% either way, so good care adds days. Once an elder passes its lifespan, the next sleep is
its last. The game shows a farewell scene and records the pet in the memorial.

Early death needs sustained neglect:

1. Health must reach 0. From full health this takes more than a day of no food or water, or a severe
   illness left untreated for days.
2. At 0 the pet **collapses**. A 24-hour countdown starts, and an alert and a vet button take over the home
   screen.
3. Emergency vet care, or medicine that raises health above 0, ends the collapse.
4. If the countdown ends, the pet dies of neglect.

Fairness rules:

- Time that passes while the game is closed cannot finish a countdown the player has not seen. If such a
  countdown would run out offline, it stops with 6 hours left. Once the player has seen the collapse
  alert, the countdown runs normally, whether the game is open or closed.
- Emergency vet care is always offered, even with too few coins. The first emergency in a life is free,
  and later ones put the wallet into debt.
- Food and water bowls let a prepared player leave for a weekend safely.

### 2.8 Life cycle

| Stage | Starts at | Changes |
| --- | --- | --- |
| Egg | 0 | Needs no care. Hatches after 15 minutes. |
| Baby | 15 minutes | Hungry and needy (×1.3). Sleeps a lot. Cannot play minigames. |
| Child | 1 day | Minigames open. Grows quickly. |
| Teen | 4 days | Moodier (moodlets ×1.2). Picks its adult form at the end. |
| Adult | 8 days | Can take a part-time job. Full stats. |
| Elder | 75% of its lifespan | Tires faster, more prone to illness, gentler moods. |

At the end of the teen stage, the average care score picks the adult **form**:

- Radiant: care 75 or more. Brighter coat, +10% mood.
- Plain: care from 45 to 75.
- Scruffy: care under 45. Duller coat, −10% mood. The pet can still be happy.

The care score is a running average of mood and health, sampled every hour of the pet's life.

## 3. Autonomy

The pet runs a utility AI. When its current activity ends, it scores every activity it can reach and
takes one. Like a Sims character, it acts for itself but only with what the home offers.

- Each piece of furniture and each bowl **advertises** activities and the needs they refill. A bed offers
  sleep and naps, a stocked bowl offers a meal, a water bowl offers a drink, a toy offers play, and a
  litter tray offers relief.
- Each need has an urgency curve, so a need at 10 matters much more than a need at 60. An activity's
  score is the sum of urgency times the refill, multiplied by trait preferences, plus a little noise. The
  pet picks at random among its top three, weighted by score.
- Free activities are always available: wandering, idling, napping on the floor (less effective), begging
  for attention, grooming (Neat pets only) and an accident when the bladder empties.
- The pet **cannot** buy anything, refill bowls, bathe fully, clean mess, take medicine or go to the vet.
  When it needs one of these, it signals: it begs at an empty bowl, whines when dirty or looks ill. The
  home screen shows the signal and the event log records it.
- Bowls hold a limited stock. A basic bowl holds 3 meals, and an Auto Feeder holds 8. The player fills
  them from inventory food. The pet eats from a bowl whenever hunger is low enough.
- Toys wear out with use and eventually break.
- At night (22:00 to 07:00 pet time) the pet prefers sleep. It wakes when energy is full or at morning.

Player commands go into a queue of up to three. A command interrupts autonomy, but the pet can refuse
it. A refusal is more likely when mood is low, when energy is low (for play) or when a trait applies
(Loner for cuddles, Picky for disliked food). A refusal costs nothing and the pet says why.

## 4. Player actions

| Action | Needs | Effect |
| --- | --- | --- |
| Feed | A food item | Hunger, possibly a moodlet (liked or disliked food), weight. |
| Give drink | A drink item | Thirst, sometimes energy (Berry Fizz) or comfort (warm milk). |
| Fill bowl / water | Food in inventory; water is free | Restocks a bowl for autonomy. |
| Pet | none | Social +15, comfort +5. Loners may refuse. |
| Play | A toy, or bare hands | Fun, social, energy cost, weight loss. |
| Bathe | Soap (Flea Shampoo also cures fleas) | Hygiene to 100. Some pets dislike it. |
| Clean | none | Removes mess. |
| Put to bed / wake | none | Starts or ends sleep. Waking early gives a "Groggy" moodlet. |
| Give medicine | A medicine item | Treats the matching illness. Other medicine has no effect. |
| Dress | Clothes or accessories | Equips by slot. Comfort, warmth and a "New look" moodlet. |
| Minigame | Child or older, energy 20 or more | Earns coins, raises fun and costs energy. |
| Work | Adult | The pet is away for 2 hours and earns coins. Its needs drop while it works. |

## 5. Time

### 5.1 Pace

Everything runs on pet time. At Normal pace, pet time equals real time. Settings offer Gentle (×0.5),
Normal (×1) and Brisk (×2). Pace multiplies every rate and timer, including aging. Verification and
development builds can override it with an environment variable.

### 5.2 Day and weather

Pet time starts at the local clock at hatching. Night runs from 22:00 to 07:00. Each pet day rolls a
weather condition: Mild, Sunny, Rainy, Cold or Hot. Cold lowers comfort unless the pet wears warm clothes
and adds Sniffles risk. Hot raises thirst. Rainy days lower fun, but indoor toys give more of it.

### 5.3 Offline time

When the game opens, the time since the last save is simulated in one-minute steps with full autonomy.
Absences longer than 30 days count as 30 days. A clock moved backwards counts as no time. After the
catch-up, a summary card lists what happened: meals eaten, accidents, illnesses and the current alerts.

## 6. Economy

The wallet starts with 150 coins.

| Income | Amount |
| --- | --- |
| Daily allowance | 30 coins for the first session of each real day. 7 days in a row: +50 bonus. |
| Treat Catch minigame | 1 coin per treat, 5 per golden treat. 45-second rounds. About 25 to 45 coins. |
| Memory Pairs minigame | 4 coins per pair plus a time bonus. About 25 to 40 coins. |
| Part-time job (adult) | 60 coins per 2-hour shift. Costs needs. Once per pet day. |
| Selling | Items sell back for 40% of their price. |

Prices are set so that a sick pet usually costs more than the wallet holds.

| Category | Examples and prices |
| --- | --- |
| Food | Kibble 8, Veggie Bowl 12, Fish Fillet 18, Gourmet Feast 30, Cookie 5 (snack) |
| Drink | Spring Water 3, Berry Fizz 7, Warm Milk 6 |
| Medicine | Cough Syrup 45, Tummy Tonic 50, Flea Shampoo 40, Fever Reducer 90, Bandage 35, Mood Tea 30 |
| Vet | Checkup 0 (diagnosis), treatment 150, vaccine 120, emergency care 250 (first one free) |
| Hygiene | Soap 10 (3 uses) |
| Toys | Yarn Ball 25, Squeaky Duck 40, Puzzle Cube 90, Bouncy Ring 60 |
| Furniture | Straw Bed 0 (starter), Cushion Bed 150, Cloud Bed 600, Basic Bowl 0 (starter), Auto Feeder 350, Water Bowl 0 (starter), Fountain 300, Litter Tray 0 (starter), Heater 220, Fan 180, Rug 120, Plant 80 |
| Houses | Cardboard Box 0 (2 furniture slots), Wooden Hut 800 (4), Cottage 2,500 (6), Manor 6,000 (8). A better house raises comfort. |
| Clothes | Wool Scarf 60 (warm), Rain Coat 90 (rain), Knit Sweater 120 (warm), Sun Hat 50 (heat), Party Hat 30, Bow Tie 40 |
| Accessories | Star Glasses 70, Bell Collar 55, Flower Crown 45, Tiny Backpack 110 |

Clothes use four slots: head, face, neck and body. Clothes matter in cold, rain or heat, and each new
piece gives a moodlet.

## 7. Minigames

Minigames are short. Each one needs a child or older pet with energy 20 or more. A round costs 10 energy
and gives 25 fun and 10 social.

1. **Treat Catch.** The pet slides along the floor to catch falling treats and dodge pebbles. A golden
   treat gives a bonus. Three pebbles end the round early. Left/right or the pointer moves the pet.
2. **Memory Pairs.** A 4×3 grid of face-down cards. Click two to flip them. A pair stays up. The
   round ends when every pair is found or after 60 seconds.

More minigames can be added through the minigame specification.

## 8. Home and housing

The home is one room per house tier, with furniture slots. The starter Cardboard Box has two slots,
filled by a Straw Bed and a Basic Bowl. The water bowl and litter tray are always present and take no
slot. Furniture changes comfort and which activities autonomy can choose. Moving house carries the
furniture across; anything over the new slot limit goes back to inventory.

## 9. Generations and memorial

After death the memorial records the name, species, form, age, cause of death, care score and generation
number. The player then starts a new egg. Half of the remaining coins and all owned houses, furniture
and clothes carry over, and the generation counter goes up. Debt does not carry over.

## 10. Screens

| Screen | Content |
| --- | --- |
| Create | Species, name, appearance and traits, with a preview of the pet. |
| Home | The pet in its room with furniture, need bars, mood, health, age and stage, coins, the current activity and signal, the weather and time, alerts, and the actions in section 4. |
| Shop | Category tabs, a paged item list with prices, buy and sell. |
| Items | Inventory grouped by category. Use, fill bowl, place furniture, equip. |
| Wardrobe | The four slots, equip and unequip. |
| Vet | Diagnosis, treatment, vaccine and emergency care. |
| Games | Minigame picker, best scores, then the minigame itself. |
| Status | Traits, likes and dislikes, moodlets, care score, weight, lifespan stage and the event log. |
| Memorial | Past pets and the new-egg button. |
| Settings | Pace, reset game (with confirmation). |
| Away summary | Shown once after offline catch-up. |

## 11. Saving

The game saves on every important action, every 60 seconds, and on quit. It writes the user's data
directory atomically and keeps one backup. A corrupt save falls back to the backup. The save stores its
schema version, so later versions can migrate it.

## 12. Out of scope for the prototype

These are not in the prototype: final art, animation, audio, voice repetition, phone builds, cloud saves,
operating-system notifications, multiplayer visits, breeding and monetization. The systems leave room for
them: presentation is separate from simulation, and items, species, traits and illnesses are data.

## 13. Success criteria

- A pet can be created, raised through every stage and die of old age, with the full life passing at the
  verification pace.
- Neglect leads to collapse and death only through the stated rules, never during offline time.
- A sick pet forces a trip to the shop or vet, and coins come from minigames.
- With stocked bowls, the pet survives two days alone in good health.
- Every rule above is traced to a specification requirement and an automated test (`Docs/Tasks.md`).
