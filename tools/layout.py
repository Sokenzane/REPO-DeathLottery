"""Shared dial dimensions in the 1024 px rim frame, clockwise from noon."""
NAMES = ("Resurrection", "Life Insurance", "Last Will", "Funeral Tax",
         "Hungry Monster", "Booby-Trapped Coffin", "Nothing", "Exquisite Corpse")
COLORS = ("08B48A", "E69122", "498EE6", "B63465", "EB4837", "9852CC", "466078", "FFBB23")
ORDER = (0, 4, 2, 6, 3, 5, 7, 1, 6, 2, 5, 3)
WEIGHTS = (4, 10, 17, 18, 10, 17, 22, 2)
ARCS = [WEIGHTS[k] * 3.6 / ORDER.count(k) for k in ORDER]
EDGES = [-ARCS[0]/2]
for width in ARCS:
    EDGES.append(EDGES[-1]+width)
INNER, OUTER, TRACK = 144, 420, 312
HINGE = 492
BORDER = 64
