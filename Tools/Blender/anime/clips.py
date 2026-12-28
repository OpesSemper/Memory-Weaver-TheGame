"""Pose tables and clip lists for people. Angles follow motion.py and stay within check_anatomy.py; the fight timings follow the combat rules in Rust."""
from motion import breathing, gait, keyed, over, pose

CALM = pose(ArmR=(4, 0, 7), ArmL=(4, 0, -7), ForeR=(-12, 0, 0), ForeL=(-12, 0, 0), LegR=(2, 8, 3), LegL=(-2, -8, -3), ShinR=(3, 0, 0), ShinL=(5, 0, 0))
ARMED = over(CALM, pose(ArmR=(10, 0, 11), ForeR=(-14, 0, 0), HandR=(52, 12, 0)))      # the sword hangs beside the leg, tip low
GUARD = pose((0, -.09, 0), Hips=(0, 28, 0), Chest=(6, -14, 0), Head=(0, -14, 0), ArmR=(-28, 18, 16), ForeR=(-58, 0, 0), HandR=(6, -22, 0),
             ArmL=(-22, -10, -16), ForeL=(-62, 0, 0), LegR=(16, 0, 10), ShinR=(26, 0, 0), LegL=(-30, 0, -8), ShinL=(24, 0, 0))
HIGH = pose((-.04, -.12, -.06), Hips=(0, 44, 0), Chest=(4, 34, 0), Head=(0, -52, 0), ArmR=(-98, 62, 0), ForeR=(-44, 0, 0), HandR=(10, 40, 0),
            ArmL=(-50, -34, -10), ForeL=(-40, 0, 0), LegR=(24, 0, 12), ShinR=(30, 0, 0), LegL=(-26, 0, -8), ShinL=(26, 0, 0))
LOW_LEFT = pose((.05, -.17, .16), Hips=(0, -34, 0), Chest=(14, -34, 0), Head=(0, 44, 0), ArmR=(-52, -50, 0), ForeR=(-14, 0, 0), HandR=(84, -10, 0),
                ArmL=(26, 0, -42), ForeL=(-40, 0, 0), LegR=(30, 0, 8), ShinR=(22, 0, 0), LegL=(-52, 0, -6), ShinL=(48, 0, 0))
BACK_LEFT = pose((.05, -.18, .06), Hips=(0, -44, 0), Chest=(14, -44, 0), Head=(0, 56, 0), ArmR=(-62, -74, 0), ForeR=(-44, 0, 0), HandR=(20, -30, 0),
                 ArmL=(20, 0, -36), ForeL=(-46, 0, 0), LegR=(26, 0, 8), ShinR=(24, 0, 0), LegL=(-46, 0, -6), ShinL=(50, 0, 0))
RISE = pose((-.03, -.10, .20), Hips=(0, 34, 0), Chest=(-6, 40, 0), Head=(0, -46, 0), ArmR=(-112, 66, 0), ForeR=(-8, 0, 0), HandR=(64, 12, 0),
            ArmL=(-30, -40, -20), ForeL=(-36, 0, 0), LegR=(-44, 0, 8), ShinR=(42, 0, 0), LegL=(30, 0, -8), ShinL=(22, 0, 0))
OVERHEAD = pose((0, .02, -.05), Hips=(0, 16, 0), Chest=(-20, 10, 0), Head=(14, -20, 0), ArmR=(-156, 10, 0), ForeR=(-76, 0, 0), HandR=(10, 0, 0),
                ArmL=(-150, -14, 0), ForeL=(-78, 0, 0), LegR=(20, 0, 8), ShinR=(22, 0, 0), LegL=(-36, 0, -6), ShinL=(60, 0, 0))
CLEAVE = pose((0, -.30, .24), Hips=(10, -6, 0), Chest=(40, -4, 0), Head=(-34, 6, 0), ArmR=(-46, -8, 0), ForeR=(-8, 0, 0), HandR=(58, 0, 0),
              ArmL=(-44, 16, 0), ForeL=(-18, 0, 0), LegR=(36, 0, 10), ShinR=(38, 0, 0), LegL=(-76, 0, -6), ShinL=(74, 0, 0))
SLIP = pose((0, -.36, .10), Chest=(44, 0, -10), Head=(-34, 0, 8), ArmR=(34, 0, 26), ForeR=(-24, 0, 0), HandR=(40, 0, 0), ArmL=(-40, 0, -20), ForeL=(-70, 0, 0),
            LegR=(36, 0, 8), ShinR=(54, 0, 0), LegL=(-72, 0, -6), ShinL=(84, 0, 0))
FLINCH = pose((0, -.12, -.12), Chest=(-18, 18, 8), Head=(-16, -10, -8), ArmR=(-20, 30, 36), ForeR=(-40, 0, 0), ArmL=(-40, 0, -46), ForeL=(-56, 0, 0),
              LegR=(28, 0, 10), ShinR=(30, 0, 0), LegL=(-16, 0, -10), ShinL=(26, 0, 0))
KNEEL = pose((0, -.50, 0), Chest=(26, 0, 0), Head=(18, 0, 0), ArmR=(-30, -10, 6), ForeR=(-50, 0, 0), ArmL=(-52, 24, 0), ForeL=(-96, 0, 0),
             LegR=(8, 0, 6), ShinR=(84, 0, 0), LegL=(-88, 0, -6), ShinL=(86, 0, 0))
REACH = pose((0, -.08, .05), Chest=(6, 14, 0), Head=(-8, -10, 0), ArmL=(-96, -12, 0), ForeL=(-8, 0, 0), ArmR=(14, 0, 18), ForeR=(-40, 0, 0),
             LegR=(18, 0, 6), ShinR=(20, 0, 0), LegL=(-24, 0, -6), ShinL=(18, 0, 0))
CAST_BACK = pose((0, -.05, -.05), Chest=(-8, -12, 0), ArmL=(-60, 20, 0), ForeL=(-100, 0, 0), ArmR=(-60, -20, 0), ForeR=(-100, 0, 0))
CAST_OUT = pose((0, -.08, .06), Chest=(8, 8, 0), Head=(-4, 0, 0), ArmL=(-96, -6, 0), ForeL=(-6, 0, 0), ArmR=(-88, 26, 0), ForeR=(-34, 0, 0),
                LegR=(18, 0, 6), ShinR=(20, 0, 0), LegL=(-22, 0, -6), ShinL=(18, 0, 0))
WORRIED = pose((0, -.02, 0), Chest=(8, 0, 0), Head=(10, 8, 0), ArmR=(-38, -26, 4), ForeR=(-104, 0, 0), ArmL=(-34, 24, -4), ForeL=(-96, 0, 0))
GIVE = pose(Chest=(6, 8, 0), ArmL=(-58, 6, 0), ForeL=(-34, 0, 0))
SIT = pose((0, -.47, 0), Chest=(12, 0, 0), Head=(14, 0, 0), LegR=(-84, 8, 0), ShinR=(82, 0, 0), LegL=(-84, -8, 0), ShinL=(82, 0, 0),
           ArmR=(-34, -16, 10), ForeR=(-72, 0, 0), ArmL=(-34, 16, -10), ForeL=(-72, 0, 0))
SHOUT = pose((0, -.05, .05), Chest=(-10, 0, 0), Head=(-10, 0, 0), ArmL=(-128, 10, 0), ForeL=(-86, 0, 0), ArmR=(-100, -20, 0), ForeR=(-84, 0, 0))

T = 1 / 60


def attack(back, back_end, out, start, end, total, hold):
    """Wind up, strike between the frames that connect, hold, then return to guard."""
    return keyed(GUARD, (0, back), (start * .62 * T, back_end), (end * T, out), (end * T + hold, out), (total * T, GUARD))


def partner(m):
    m.clip("Idle", 180, breathing(ARMED, 180), loop=True)
    m.clip("Guard", 120, breathing(GUARD, 120, 1.2), loop=True)
    m.clip("Walk", 64, gait(ARMED, 64, 0), loop=True, drop=.07)
    m.clip("Run", 40, gait(ARMED, 40, 1), loop=True, drop=.085)
    m.clip("Attack1", 30, attack(HIGH, HIGH, LOW_LEFT, 8, 12, 30, .09))
    m.clip("Attack2", 32, attack(LOW_LEFT, BACK_LEFT, RISE, 8, 12, 32, .09))
    m.clip("Attack3", 48, attack(OVERHEAD, OVERHEAD, CLEAVE, 15, 20, 48, .17))
    m.clip("Dodge", 26, keyed(GUARD, (0, GUARD), (4 * T, SLIP), (14 * T, SLIP), (26 * T, GUARD)))
    m.clip("Hurt", 25, keyed(GUARD, (0, GUARD), (.05, FLINCH), (.16, FLINCH), (25 * T, GUARD)))
    m.clip("Reach", 21, keyed(ARMED, (0, ARMED), (.35, REACH)))
    m.clip("Kneel", 30, keyed(ARMED, (0, ARMED), (.5, KNEEL)))


def eren(m):
    m.clip("Idle", 180, breathing(CALM, 180), loop=True)
    m.clip("Walk", 58, gait(CALM, 58, 0, sword=False), loop=True, drop=.07)
    m.clip("Run", 36, gait(CALM, 36, 1, sword=False), loop=True, drop=.085)
    m.clip("Cast", 84, keyed(CALM, (0, CALM), (.14, CAST_BACK), (.24, CAST_BACK), (.36, CAST_OUT), (1.05, CAST_OUT), (1.4, CALM)))
    m.clip("Worried", 150, breathing(over(CALM, WORRIED), 150, 1.4), loop=True)
    m.clip("GiveHand", 102, keyed(CALM, (0, CALM), (.35, GIVE), (1.3, GIVE), (1.7, CALM)))


def villager(m):
    m.clip("Idle", 200, breathing(CALM, 200), loop=True)
    m.clip("Walk", 66, gait(CALM, 66, 0, sword=False), loop=True, drop=.07)
    m.clip("SitTie", 120, breathing(SIT, 120, 1.6), grounded=False, loop=True)
    m.clip("Shout", 120, keyed(CALM, (0, CALM), (.25, SHOUT), (1.6, SHOUT), (2.0, CALM)))
