# Anatomy standard for characters

For people and for every race built like people. The numbers live in `anatomy.py` (bones and joints) and `muscles.py`; `check_anatomy.py` tests bodies and clips against them.

## Why arms looked wrong

An arm does not turn in a fixed socket. The socket sits on the shoulder blade, which hangs from the collar bone, and both move with the arm. Of every three degrees an arm rises, about one comes from the shoulder blade. Without that, a raised arm bends inside the chest: the shoulder stays low, the chest folds and the arm looks too short.

## Skeleton

`Chest > Clavicle > Scapula > UpperArm > Forearm > Hand`. Two helpers under `Scapula` only carry skin: `Deltoid` turns half way over the joint, `UpperArmRoll` takes up half of the arm's own roll. Poses never name these bones. They follow from where the upper arm points (`Mover.shoulder`), so no pose can raise an arm out of a shoulder that stays down.

| Upper arm raised | Blade turns up | Blade tips back | Collar bone up | Collar bone back, arm sideways | Collar bone back, arm in front |
|---|---|---|---|---|---|
| 30 | 5 | 2 | 2 | 3 | -2 (forward) |
| 60 | 16 | 6 | 5 | 7 | -3 |
| 90 | 27 | 10 | 7 | 11 | -4 |
| 120 | 38 | 16 | 9 | 15 | 4 |
| 150 | 47 | 21 | 11 | 18 | 14 |
| 175 | 54 | 25 | 13 | 20 | 20 |

Degrees from hanging arms, against the chest. The arm also rolls outward by up to 45 degrees as it rises.

### Bones between the two of a hinge

`Elbow` and `Knee` have skin and no pose of their own: they turn half as far as the joint bends (`Mover.hinges`). The game blends bones in a straight line, and skin that two bones pull at cuts across the corner, so a limb bent by an angle keeps only cos(angle / 2) of its thickness: 71% at 90 degrees, 38% at 135.

A weight function gives a whole limb to `Elbow` or `Knee`; `motion.bind` shares it out between the three bones by the angle round the joint (`anatomy.fold`):

- Outside, at the kneecap and the tip of the elbow, the bone between holds at most 65%. With all of it the corner stood out as a point from 130 degrees on.
- Inside, the bend is spread evenly, so the skin gathers instead of folding over itself. Where it did, the game's outline showed as dark specks.
- Layers worn over each other bend by the same rule and stay in order.

What bends needs an even mesh. Thinned to long triangles, it shows them as lines: `Part.build(firm=...)` leaves the mesh whole at a joint. A stiff cuff belongs beside a joint, not on it: Eren's sleeves end 3.8 cm above the elbow.

Narrowest place left at the joint, as a share of its width at rest, without these bones and with them:

| | Eren | Partner | Villager |
|---|---|---|---|
| Knee at 90 | .67, .89 | .71, .91 | .71, .91 |
| Knee at 135 | .35, .78 | .41, .81 | .41, .81 |
| Elbow at 90 | *, .82 | .75, .78 | .79, .88 |
| Elbow at 145 | *, .81 | .60, .73 | .57, .82 |
| Knee, worst frame of the clips | .61, .87 | .65, .89 | .76, .92 |

\* His elbow was hidden in the cuff, and no ring of skin could be compared.

Skin at the knee that is turned over, in square centimetres at 110 degrees: Eren 104 without, 19 with; partner 19 and 8; villager 31 and 21. At 90 degrees it is 3 or less. Past about 100 degrees thigh and calf press into each other, and some of it stays.

Most of the stretched skin (triangles under half or over twice their size, 1.07% of the partner's surface on average over the clips) is the skirt of the coat at the hip. A bone between hips and thigh made that worse, and one at the wrist or ankle changed nothing, so there are none.

The way of working comes from [conceptual-smooth-rigging](https://github.com/gokayfem/conceptual-smooth-rigging) (Gökay Aydoğan, MIT, commit 749eeba, read 2027-01-01): hold the pose that looks wrong, measure the posed surface, find the cause, make the smallest repair, then test whole clips, both sides and poses it was not made for. None of its code, add-ons (GPL) or sample models is used. Its live corrections inside Blender do not reach Unity; bones do.

## Proportions of an adult

Shares of the height without hair volume.

| Part | Share | At 1.72 m |
|---|---|---|
| Upper arm, joint to joint | .187 | 32 cm |
| Forearm, elbow to wrist | .145 | 25 cm |
| Collar bone | .090 | 15.5 cm |

Quick test: with an arm straight up, the elbow is about level with the top of the head, and the shoulder has risen 5 to 6 cm.

### At 12 years

Arms already have 98% of an adult's share of the height: `anatomy.CHILD` has .183 above the elbow and .143 below. Boys of 12 measured 32.3 cm from shoulder to elbow at 155.5 cm, men of 20 to 29 measured 37.4 cm at 176.1 cm. That measure ends at the tip of the elbow, not at the joint, so only the ratio between the two ages is used. The joint limits below hold too: means for ages 9 to 19 are the same or a little larger.

Muscles are smaller than an adult's scaled down to the same height. `muscles.CHILD` gives, against that adult: deltoid .55, triceps .72, elbow flexors .80, quadriceps .80, and `CHILD_MASS`, the mean .72, for the rest, for which no source was found. The boys measured were 9 and 11 years old, seven and nine of them, so this is a guide and not a norm.

Eren (`rig_eren.py`) uses all of this at 1.46 m without hair. His shoulders are narrower and his hands smaller than a real child's, and his head is larger. That is his approved design and stays. In the quick test his elbow ends 3 cm below the top of his head, because the head is large.

## Limits of a healthy adult, moving on their own

| Joint | Most | Note |
|---|---|---|
| Upper arm raised | 172 | against the chest. Past that, people lean the upper back: about 13 degrees with both arms up |
| Upper arm straight back | 60 | 45 to 60 is normal |
| Elbow | 150 | never the other way |
| Hip forward / back | 134 / 18 | past 18 the pelvis tips forward and the lower back arches. `Mover.pelvis` does this, up to 22 |
| Knee | 142 | |

With both arms overhead to swing, bend the elbows. Straight arms at the limit look stiff and hide the face.

## Shape of the shoulder

`upper_body.py` lays the skin over the muscles that run from trunk to arm: trapezius (neck to shoulder), deltoid (over the joint, ending half way down the arm), pectoral (front wall of the armpit) and latissimus (back wall). It is made with the arms held out, then carried back to the rest pose. A body that already has a mesh keeps it and takes its weights from `Shoulder.share`.

## Muscles

A muscle is a string from bone to bone over the points it bends around.

1. Tendons keep their length. The belly between them takes up the whole change when a joint moves.
2. The volume never changes. What a belly loses in length it gains in thickness, hardly in width: thickness times 1 / length ratio.
3. Muscles work in pairs. When the biceps shortens and swells, the triceps stretches and flattens.
4. A muscle bulges where its belly is, not at the joint. Forearm and calf are thick near the elbow and knee and all tendon at the wrist and heel.

| Group (rig bone) | Hangs on | Holds | cm3, one side |
|---|---|---|---|
| Pectoral | Chest | chest, three strands | 290 |
| Latissimus | Chest | latissimus, infraspinatus, lower back* | 580 |
| Trapezius | Clavicle | neck to shoulder blade* | 170 |
| DeltoidMuscle | Scapula | cap of the shoulder, three heads | 380 |
| Biceps | UpperArm | biceps, brachialis | 288 |
| Triceps | UpperArm | triceps | 372 |
| ForearmOut, ForearmIn | Forearm | extensors, flexors | 170, 238 |
| Abdominal | Spine | belly*, side of the waist* | 340 |
| Glute | Hips | gluteus maximus, medius and minimus | 1480 |
| Quad | Thigh | front of the thigh | 1650 |
| Hamstring | Thigh | back and inside of the thigh | 1570 |
| Calf | Shin | gastrocnemius, soleus, shin | 1040 |

For an adult of 1.70 m, between the women and the men measured. * No source found: set by eye.

In the rig each group is one bone per side that lies along the belly: Y along it, Z the way it thickens. `Mover.flex` keys its place, turn and scale (1, length, 1 / length) from where the other bones are, so poses never name it. Skin near a belly takes part of its weight from that bone: `UpperBody.weights` for bodies made here, `muscles.gripped` for finished ones. `grip` is how much comes through: .85 for skin, .8 for a coat, less where it lies on the shoulder or the waist.

A belly is shown between .62 and 1.45 of its length at rest. Chest and latissimus lie round the rib cage while ours run straight, so an arm far across the chest or straight up overstates them, and they stop at that limit.

`build_body.py` makes the pattern body, in training clothes, with these muscles as its actual shape, and pictures of it with and without skin.

## Order of a stroke

A person who throws or strikes does not turn every joint at once. The hips reach their top speed first, then the trunk, the elbow and the arm, so each part adds to the speed of the one before. Measured in baseball pitches, as shares of the time from foot contact to release: pelvis 25 to 39%, upper trunk 51 to 52%, elbow 90 to 95%, arm 102 to 104%. No study of a whole body swinging a sword was found, so the order is taken from throwing.

`STROKE` in `clips.py` says when each part turns, as shares of the stroke. Where each joint is fastest:

| Slash | Hips | Chest | Arm | Forearm | Hand |
|---|---|---|---|---|---|
| Attack1 | 26% | 40% | 58% | 62% | 72% |
| Attack2 | 26% | 39% | 57% | 60% | 72% |
| Attack3 | 21% | 40% | 58% | 62% | 72% |

- The hand is done on the last frame that hits, and the blade crosses in front of the body within a quarter of a frame of where it did when all joints turned together. The rules of the fight need no change.
- "Arm" is the whole swing at the shoulder. The 102 to 104% of a pitcher is the arm spinning about its own length, which the clips do not keep apart, so compare the hips, chest and forearm.
- The spread is smaller than in a pitch, because a slash here takes 7 to 11 frames.
- When the hips lead, the arm is still high as the blade comes round. `LAID` lays the blade back first, so that Attack1 still cuts at the height of a body.
- To give all joints the same timing again, set every share to `(0, 1)`.

## Races built like people

1. Same bones, same order, same rhythm. That is what makes a body read as built like ours.
2. Lengths and widths are free. Give the joints to `anatomy.Shoulder` with the body's height. The quick test above then shifts: longer arms put the elbow over the head.
3. `reach` scales how far the whole girdle travels, 1 for people. Lower is stiffer (heavy, armoured), higher is looser (climbers). In apes the socket itself points further up, which suits a climbing race.
4. Joint limits stay human unless the design of the race says otherwise. Write the exception down with the race.
5. The same muscles on the same bones. `mass` scales every volume (1 for people), `girth` the trunk, `arm` the length of the arms, with `height` for the whole. A race whose trunk is not like ours uses the muscles of the limbs only (`groups`).
6. Body traits of a race in the story are not decided here. They need approval first.

Tested on the partner (both bodies), the villager, Eren and a tall humanoid whose arms are 21% of its height above the elbow and 20% below, with .45 of a person's muscle in the limbs.

## Checks

```
blender -b --factory-startup --python-exit-code 1 -P check_anatomy.py
```

It also bends the elbow and compares the muscles with measured ones: over 100 degrees the biceps shortens by 6.9 cm (measured about 7.2), over 90 degrees the triceps lengthens by 2.8 cm (about 3.6).

It checks the order of a stroke in the three slashes, and that the hand has arrived on the last frame that hits.

It bends a slice through a knee to 90, 100 and 135 degrees, with the bone between and without, and measures its thickness and how much of its side folds over itself.

Then look at pictures with the arms at 0, 90, 120 and 170, sideways and in front, from the front and the back, with the elbow bent and in a squat.

## Not covered yet

- Twisting of the forearm, and fingers.
- The skirt of a coat over a raised thigh: cloth that stretches with the leg instead of falling.
- Muscles that tense without the joint moving, and flesh that shakes after a hit.

## Sources

Read 2026-12-28.

- Rhythm of collar bone, blade and arm, bone pins in 12 adults: [Ludewig 2009](https://pmc.ncbi.nlm.nih.gov/articles/PMC2657311). Its ratio is 2.1 to 2.4 : 1.
- Shoulder blade, bone pins in 8 adults: [McClure 2001](https://pages.uoregon.edu/biomech/obl/articles/2001_mcclure_jses2001.pdf). Its ratio is 1.7 : 1, which the table above follows.
- Range of the collar bone: [Physiopedia](https://physio-pedia.com/Sternoclavicular_Joint)
- Limits of shoulder, elbow, hip and knee, ages 20 to 44, the larger mean of women and men: [CDC](https://archive.cdc.gov/www_cdc_gov/ncbddd/jointrom/index.html)
- Arm straight back: [Healthline](https://www.healthline.com/health/shoulder-range-of-motion)
- Leaning of the upper back with both arms up, 21 men: [Edith Cowan University](https://ro.ecu.edu.au/ecuworks2012/448)
- Pelvis tips further when the hip extends less, 14 runners: [Schache 2000](https://pmc.ncbi.nlm.nih.gov/articles/PMC1724219). It gives no angle in the abstract; 22 degrees is our choice.
- Arm lengths: [Contini](https://www.oandplibrary.org/al/1972_01_001.asp) (.189 and .145). Collar bone, 100 adults: [PMC5405352](https://pmc.ncbi.nlm.nih.gov/articles/PMC5405352)
- Raised arm in drawing: [Life Drawing Academy](https://lifedrawing.academy/drawing-lessons/how-to-draw-shoulder-girdle), [front and back of the armpit](https://chestofbooks.com/arts/drawing/Anatomy/The-Armpit-The-Neck-Movements-Of-The-Neck.html)
- Shoulders of apes: [PMC4586873](https://pmc.ncbi.nlm.nih.gov/articles/PMC4586873)

Muscles, read 2026-12-30.

- Volumes of the arm and shoulder, MRI of 5 women and 5 men: [Holzbaur 2007](https://mobl.wordpress.ncsu.edu/files/2018/06/Holzbaur2007b.pdf)
- Volumes of the hip and leg, 11 women after menopause, used for the shares inside each group: [PMC7707470](https://pmc.ncbi.nlm.nih.gov/articles/PMC7707470)
- Thigh and hip volumes, 18 active men: [PMC6858406](https://pmc.ncbi.nlm.nih.gov/articles/PMC6858406). Calf and shin, 12 young adults: [PMC3274550](https://pmc.ncbi.nlm.nih.gov/articles/PMC3274550)
- A working muscle keeps its volume and grows in thickness, not width, tibialis anterior: [PMC4974924](https://pmc.ncbi.nlm.nih.gov/articles/PMC4974924). Elbow flexors, 11 men, thicker and narrower: [J Phys Ther Sci 2018](https://www.jstage.jst.go.jp/article/jpa2/30/4/30_4_169/_article)
- How far the elbow muscles shorten: [Murray 2000](https://swap.stanford.edu/was/20151211033644mp_/http://nmbl.stanford.edu/publications/pdf/Murray2000.pdf)
- Muscles as distance fields that keep their volume: [Roussellet 2018](https://users.cs.utah.edu/~ladislav/roussellet18dynamic/roussellet18dynamic.pdf)
- Muscles in pairs, for drawing: [Creative Bloq](https://www.creativebloq.com/how-to/draw-muscles)

Children, read 2026-12-30.

- Upper arm length and height, boys of 12 and men, United States 1988 to 1994: [NHANES III](https://www.cdc.gov/nchs/data/series/sr_11/sr11_249.pdf), tables 13, 14, 20 and 21
- Forearm 20.2 cm at 146.6 cm, Chinese boys of 11 and 12: [PMC5454107](https://pmc.ncbi.nlm.nih.gov/articles/PMC5454107). Chinese men, .14 of the height: [PMC9225906](https://pmc.ncbi.nlm.nih.gov/articles/PMC9225906)
- Deltoid, triceps and elbow flexors, MRI of 7 boys of 11: [Sanchis-Moysi 2012](https://pmc.ncbi.nlm.nih.gov/articles/PMC3302769)
- Quadriceps, MRI of 9 boys of 9 and 10 men: [O'Brien 2010](https://pmc.ncbi.nlm.nih.gov/articles/PMC2871999)
- Limits of joints at 9 to 19: the CDC table above

Order of a stroke, read 2026-12-30.

- Top speeds of pelvis, trunk, elbow and arm in baseball pitches: [PMC3445080](https://pmc.ncbi.nlm.nih.gov/articles/PMC3445080)
