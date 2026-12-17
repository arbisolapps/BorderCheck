# Checkpoint research: border post layout, 1990s look, grading

Confidence key: [S] = number found in a cited source. [E] = my design estimate, no direct source. Border-specific dimensions were NOT found in public sources; most border numbers below are [E].

## 1. Dimensions

| Item | Value | Confidence / source |
|---|---|---|
| Traffic lane width (arterial) | 3.3 to 3.6 m | [S] AASHTO Green Book 2004 table as reproduced by FHWA: https://webarchive.library.unt.edu/eot2008/20080916011951/http:/safety.fhwa.dot.gov/geometric/mitigationstrategies/chapter3/3_lanewidth.htm |
| Lane width (state manual) | 12 ft (3.66 m) lanes, uncurbed shoulders 4 to 10 ft | [S] TxDOT arterials chapter: https://www.txdot.gov/manuals/des/rdw/chapter-7--arterials--4r-.html |
| Sedan turning diameter, curb to curb | about 11 to 12 m (radius 5.5 to 6 m) | [S] Audi A4 spec 11.6 m via https://en.wikipedia.org/wiki/Turning_radius . Mid-size range 5.4 to 6.0 m radius from a consumer FAQ, low confidence: https://kevinsautos.com/faq/what-is-the-turning-radius-of-a-comfortable-car.html |
| Subcompact turning radius | 4.2 to 4.8 m | [S, low] same FAQ |
| Inspection pit depth | 1.65 m standard (commercial), 1.3 m in NZ rules | [S] https://totalkare.co.uk/inspection-pit ; https://vehicleinspection.nzta.govt.nz/virms/alternative-fuels/introduction/inspection-premises-and-equipment |
| Inspection pit width / length | NZ: 0.8 to 1.0 m wide, 4 m long (10 m side entry) | [S] same NZ page |
| UK MOT bay width | 3.6 m (Class 4) | [S] https://gea.co.uk/how-long-is-an-mot-bay/ |
| Pre-primary zone before booth | at least about 200 ft (61 m) | [S, unverified page] GSA snippet, not fetched. Source listed in search: https://origin-www.gsa.gov/system/files/SDMLPoESpaceAssignmentAddendum%20Final%20Sep2022_0.pdf |
| Booth-window to driver-window gap | 1.8 to 2.5 m lateral | [E] |
| Canopy clear height | 4.8 to 5.2 m (trucks need about 4.0 m) | [E] |
| Canopy length over stop bay | 12 to 15 m | [E] |
| Walking clearance around a stopped car | at least 1.5 m, 2.0 m comfortable | [E] |
| Walkway minimum width | 1.2 m | [E] |

Note: US mega-ports are not usable as a scale reference. San Ysidro canopy is about 570 x 55 ft, far larger than a 1990s post ([S] https://www.enr.com/articles/5545-san-ysidro-land-port-s-team-tames-the-logistical-monster).

## 2. 1990s Eastern European / ex-USSR posts

- Nothing found with photos of 1990s canopy, booth, barrier or lamp details. Search returned general background only.
- [S, low] Medyka crossing handled over 3.4 million people in transit in 1995 (search snippet, source not fetched): https://neweasterneurope.eu/2022/02/28/photo-report-from-the-polish-border-where-it-is-all-hands-on-deck/nggallery/image/polish-ukrainian-border-medyka-and-przemysl-1/
- [S] Reuters archive footage of cars queuing at Shehyni (Ukrainian side), 2003, closest visual match: https://reuters.screenocean.com/record/647633
- [S] Polish Border Guard museum PDF on border signage from 1991 onward: https://www.muzeumsg.strazgraniczna.pl/muz/sluzba/infrastruktura-graniczn/od-1991/oznakowanie-granic/teksty/44096,Teksty.pdf (not fetched; check for photos).
- Working assumptions for the look [E]: concrete/asphalt with patched cracks, painted steel or wooden barrier arms with red-white stripes, a steel-frame canopy with flat tin or corrugated roof, a brick or prefab booth with a single large window, a hand-painted or stencilled sign, sodium street lamps on tall poles, scattered cones, drums, and a lot of wires.

## 3. Lighting and grading

Lamp colour:
- [S] High-pressure sodium colour temperature 2250 to 2750 K: https://brevets-patents.ic.gc.ca/opic-cipo/cpd/eng/patent/1118832/summary.html
- [S] White HPS about 2700 K, CRI about 85: https://wikipedia.com/wiki/Lucalox
- [S] Low-pressure sodium is near-monochrome yellow at 589 nm: https://lamptech.co.uk/Documents/SO%20Introduction.htm
- Mercury vapour: no Kelvin value found. Descriptions are informal and conflict (greenish or blue). [E] Treat as cool blue-green, about 4000 to 5000 K, and verify visually.

Unity URP tonemapping:
- [S] Neutral: range remap with minimal hue or saturation change; "generally a good starting point for extensive color grading": https://docs.unity.com/en-us/engine/current/manual/post-processing-and-full-screen-effects/urp/effect-list/tonemapping
- [S] ACES: "more contrasted than Neutral" and shifts hue and saturation; grading runs in ACES space: same URL.
- [S] ACES HDR not supported on Android Adreno 300-series GPUs; needs a fallback: same URL.
- No official mobile performance numbers found for either mode. Profile on Pixel 7 and a 2 GB device.

Practical grading [E]:
- Dawn: cool blue-grey sky, lift shadows slightly blue, low saturation.
- Golden hour: warm key light, sky kept neutral-cool to contrast.
- Dusk: sodium lamps as the warm source, sky deep blue; keep lamp light pools distinct.
- Rainy night: mercury-style cool fill plus sodium pools; wet asphalt reflects lamp colour.
- Avoid crushed blacks: keep shadow floor around 0.02 to 0.05 linear, do not push contrast in post.
- Bloom: threshold high (about 1.0 linear), low intensity, so only lamps, headlights and sun glow.

## Recommended layout for our game

Coordinates are metres along the lane axis (z), measured from the entry barrier. All values [E] unless marked.

| Element | Position | Size | Notes |
|---|---|---|---|
| Lane width | whole length | 3.6 m per lane | [S] 3.3 to 3.6 m arterial range |
| Kerb or island between lanes | , | 1.5 to 2.0 m | keeps walk space |
| Entry barrier arm | z = 0 | arm 4 to 5 m | barrier sits on kerb side |
| Pre-primary queue | z = 0 to 20 | queue space only | empty queue cars allowed here |
| Officer booth | z = 20 to 24, offset 3.0 m to kerb side | 2.5 x 2.5 m footprint | window faces lane |
| Canopy | z = 18 to 32 | 15 m long, clear height 4.8 m | covers booth and stop bay |
| Inspection stop bay | stop line at z = 26, car nose at z = 27 | 7 m deep, lane 3.6 m | driver window level with booth window, 2.0 m lateral |
| Inspection pit (side bay) | z = 30 to 36, offset 3.5 m to far side | bay 3.6 m wide, pit 1.0 m x 5.0 m, depth 1.6 m | pit entered by a side turn, not in main lane |
| U-turn "refused" island | z = 42 to 52 | island 2.0 m wide, radius 6 m | cars need 5.5 to 6 m radius; trucks need more |
| Exit barrier | z = 56 | arm 4 to 5 m | |
| Search hangar / impound | z = 65 onward, off-lane | | keeps inspection area clear |

Minimum clear space rules [E]:
- At least 1.5 m clear on both sides of a stopped car, 2.0 m preferred on the driver side.
- No prop, cone or drum inside the 1.5 m car envelope or the 1.2 m walkway.
- Keep the booth window clear of canopy posts: no pillar within 2.5 m of the driver window line.

Checked: Searches and page fetches above; WBDG and the GSA PDF did not return usable text. Not checked: GSA pre-primary figure (search snippet only), 1990s photos (none found), mercury lamp colour temperature.
