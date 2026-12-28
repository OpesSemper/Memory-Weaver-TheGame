# Anatomy standard for characters

For people and for every race built like people. The numbers live in `anatomy.py`; `check_anatomy.py` tests bodies and clips against them.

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

## Proportions of an adult

Shares of the height without hair volume.

| Part | Share | At 1.72 m |
|---|---|---|
| Upper arm, joint to joint | .187 | 32 cm |
| Forearm, elbow to wrist | .145 | 25 cm |
| Collar bone | .090 | 15.5 cm |

Quick test: with an arm straight up, the elbow is about level with the top of the head, and the shoulder has risen 5 to 6 cm.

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

## Races built like people

1. Same bones, same order, same rhythm. That is what makes a body read as built like ours.
2. Lengths and widths are free. Give the joints to `anatomy.Shoulder` with the body's height. The quick test above then shifts: longer arms put the elbow over the head.
3. `reach` scales how far the whole girdle travels, 1 for people. Lower is stiffer (heavy, armoured), higher is looser (climbers). In apes the socket itself points further up, which suits a climbing race.
4. Joint limits stay human unless the design of the race says otherwise. Write the exception down with the race.
5. Body traits of a race in the story are not decided here. They need approval first.

Tested on the partner (both bodies), the villager and a tall humanoid whose arms are 21% of its height above the elbow and 20% below.

## Checks

```
blender -b --factory-startup --python-exit-code 1 -P check_anatomy.py
```

Then look at pictures with the arms at 0, 90, 120 and 170, sideways and in front, from the front and the back.

## Not covered yet

- Eren (`rig_eren.py`) has the old shoulders, and his arm bones are short for his height: 12% above the elbow and 12% below, against 18.7% and 14.5%. Those shares are for adults; a source for his age is still needed.
- Twisting of the forearm, and fingers.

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
