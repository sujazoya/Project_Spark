# Level 48 safe retraction

The v21.1 fixture logged the character's original Wrist_R and Elbow_R in world coordinates. On wire 7, the wrist sampled at y = −1.275 while the live CentralTable top was around y = 0.697. The report captured a world pose from the live rig. [v21.1 replay](Evidence/v211-level48-auto.txt)

The character animator was rotating the same original arm joints while their local links were still extended. Changing the interpolation alone still produced a below-table starting pose during the first replay. The original telescopic controller now owns the arm joints and fingers from contact through retraction. The character continues animating its other joints and takes back the arm once it reaches the authored rest pose. [First v21.2 replay](Evidence/v212-level48-animation-ownership.txt)

The retraction solver steps the elbow and wrist in world space independently of parent rotation. It tests the swept arm envelope against the live tabletop plane, accounts for fingertip rotation, and checks any active arm colliders at the candidate pose. The first ownership-fixed run kept the arm above the table and stopped when the next pin blocked withdrawal. The solver now checks bounded outward and lateral movements around the connector and verifies separation from a pre-existing contact probe overlap. [Adjacent-pin replay](Evidence/v212-level48-adjacent-pin.txt)

The replay requires each cable to register through the native circuit, the original grip to open, the arm to return to rest, and the machine to finish at the official 6/6. Production review requires the v21.2 clearance evidence.

The original arm now retracts after both telescopic and fixed-range cable handling. A replay verified the first 12 registered cables and 12 completed retractions across 808 samples, with zero tabletop penetrations and a minimum signed clearance of 0.3441 m. Wire 7 attached and retracted on the ground. Wire 13 reached the supply pin in the original hand and stopped on a blocked landing corridor during transport. [12-wire replay](Evidence/v212-level48-fixed-retraction.txt)

When all initial landing options are blocked, Spark checks a short movement toward its previous approach and nearby hover poses against the same swept body geometry. It rechecks the walking landing options after a successful movement. Landing has two clearance heights available through its existing cruise planner.

A later replay stopped on wire 4 when the body clearance probe overlapped the supply-return contact during departure. The short hover recovery now checks separation from that exact departure collider at each step. An admissible separating probe starts outside the collider and moves farther away. Other colliders retain the ordinary collision checks. [Intermittent departure failure](Evidence/v212-level48-wire4-departure.txt)

One otherwise completed replay inherited an airborne stance for wire 7 and used the stationary telescopic shortcut. The performer now sends airborne starts through its landing search. The acceptance replay explicitly checks grounded fingertip contact for wire 7. [Airborne replay retained for comparison](Evidence/v212-level48-airborne-wire7.txt)

## Verified replay

Unity registered 13/13 native links, confirmed all 13 machine actions, and evaluated 6/6 after the web stopped. The latest motion replay completed 13 original-hand retractions with zero tabletop penetrations across 1100 samples. Minimum signed clearance was 0.3597 m. Wire 7 remained grounded through insertion and retraction. The native Wire Tool finished idle and the original arm released its grip and returned to rest. [Latest Unity replay](Evidence/v212-level48-safe.txt) · [First complete v21.2 replay](Evidence/v212-level48-first-pass.txt)

The exact reviewed revision is `96CEBA3B3B8090451D2C5968CCEDC7E52A51127489F73F3ED5D552A0942789A2`. The verified Spark Live command ran under a temporary in-memory test review after first rejecting production Auto Draw. The draft is ready for explicit production review. [Review draft](Drafts/Level_048_Registration_v211.json)

The reviewer can import the draft through **Project Spark > SUPER AI > Universal Auto Draw > Import Generated Mission Draft**. After confirming the ordered wires, native controls and matching evidence, enter the reviewer name and choose **Approve Selected Registration Procedure**. The Editor checks the authored revision and the passing clearance log before showing the production approval dialog.
