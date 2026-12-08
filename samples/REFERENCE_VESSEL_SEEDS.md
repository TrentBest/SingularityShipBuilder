# Reference Vessel Intent Seeds

These are deliberately incomplete starting briefs for the first Ship Builder demonstrations. They are not engineering designs, verified specifications, production-ready vessels or safety claims. Each value below is tagged by its origin so the progressive builder can ask the next useful question instead of silently filling gaps.

## 01 — 20-foot sailboat

**Status:** seed intent only

| Field | Captured intent | Origin |
|---|---|---|
| Vessel family | Marine sailboat | User brief |
| Target length overall | 20 ft / 6.096 m | User brief; exact unit conversion |
| Mission | Unspecified | Open question |
| Hull arrangement | Unspecified | Open question |
| Beam, draft, displacement | Unspecified | Open question |
| Rig, sail plan, appendages | Unspecified | Open question |
| Materials and structure | Unspecified | Open question |
| Crew, payload, operating waters | Unspecified | Open question |

## 02 — 35-foot sailboat

**Status:** seed intent only

| Field | Captured intent | Origin |
|---|---|---|
| Vessel family | Marine sailboat | User brief |
| Target length overall | 35 ft / 10.668 m | User brief; exact unit conversion |
| Mission | Unspecified | Open question |
| Hull arrangement | Unspecified | Open question |
| Beam, draft, displacement | Unspecified | Open question |
| Rig, sail plan, appendages | Unspecified | Open question |
| Materials and structure | Unspecified | Open question |
| Crew, payload, operating waters | Unspecified | Open question |

## 03 — MODX 70 reference / crewless data-centre variant

**Status:** reference vessel identified; proposed variant remains concept intent only

The vessel you were remembering is the **MODX 70**: a 70-foot catamaran with two inflatable, automated and retractable Aeroforce wingsails, electric propulsion, solar generation and hydrogeneration. The naval architect is VPLP Design. See the [manufacturer's MODX 70 page](https://modx-catamarans.com/en/) and [VPLP's design account](https://www.vplp.fr/en/news/modx-70-the-culmination-of-a-revolutionary-design/).

### Published reference-vessel facts

| Field | Published reference | Provenance |
|---|---|---|
| Vessel family | Cruising catamaran | MODX Catamarans |
| Length overall | 70 ft / 21.33 m | MODX Catamarans |
| Beam | 10 m | MODX Catamarans |
| Draft | 2 m | MODX Catamarans |
| Wing arrangement | 2 inflatable, automated, retractable wingsails | MODX Catamarans / VPLP |
| Wing area | 2 × 125 m² | MODX Catamarans |
| Solar panel area / power | 70 m² / 15 kWp | MODX Catamarans current specification |
| Battery bank | 250 kWh | MODX Catamarans current specification |
| Electric motors | 2 × (2 × 20 kW) | MODX Catamarans current specification |
| Hydrogeneration | 3–10 kWp depending on speed | MODX Catamarans |
| Light displacement | 30 t | MODX Catamarans current specification |
| Maximum displacement load | 34 t | MODX Catamarans current specification |
| Naval architecture | VPLP Design | MODX Catamarans / VPLP |

**Source-version caution:** the manufacturer's older downloadable brochure reports different figures for some items (including battery capacity, solar power and displacement). These are not to be averaged or silently combined. A real design record must retain source URL, publication/revision date, units and the exact selected source version.

### Your proposed variant — captured intent, not MODX production specification

| Field | Captured intent | Origin |
|---|---|---|
| Vessel family | MODX 70-inspired electric sailing catamaran | User brief + identified reference |
| Operation | Autonomous; no planned crew | User brief |
| Energy/propulsion | Fully electric, with sail/wind propulsion | User brief; reference has electric motors, wings, solar and hydrogeneration |
| Compute accommodation | Four micro-data-centre spaces | User brief |
| Compute-space arrangement | Forward and aft, port and starboard, to distribute mass | User brief |
| Compute load, mass and equipment envelope | Unspecified | Open engineering questions |
| Cooling, ventilation and fire protection | Unspecified | Open engineering questions |
| Electrical distribution, redundancy and energy budget | Unspecified | Open engineering questions |
| Structural layout, stability and loading | Unspecified | Open engineering questions |

**Important layout distinction:** the manufacturer's older brochure describes two crew cabins, while the current product page lists passenger/crew capacity rather than four crew cabins. The four-compute-space arrangement is therefore a redesign of the interior/technical spaces, not a documented feature of the MODX 70. The builder must ask where those four spaces fit and what accommodations or service areas they displace.

Automated wings and electric propulsion do not, by themselves, establish fully autonomous, crewless operation. Navigation, collision avoidance, weather routing, remote supervision, fault response, emergency procedures, communications loss, maintenance and safe harbor entry remain separate autonomy requirements.

### Questions the builders must surface

The data-centre arrangement is a particularly useful example of why progressive detail matters. The builder should ask for equipment mass and envelope, rack orientation, electrical demand, heat rejection, cooling redundancy, fire suppression, ventilation, moisture protection, vibration isolation, access/maintenance clearances, cable routes and emergency shutdown behavior. It should then expose their effects on longitudinal/transverse mass distribution, centre of gravity, trim, stability, structural loads, power generation/storage and autonomous fault handling.

No data-centre loads, battery additions, sail dimensions, displacement changes, stability values or range values have been invented for the proposed variant. Published MODX specifications are reference evidence, not proof that the proposed modifications remain feasible.

## Demo rule

The first demos should let a visitor open each seed, see which facts are user intent and which are unanswered, and progressively deepen the brief. A visual vessel may be a clearly labelled concept projection until geometry and physical analysis are implemented. Never present a placeholder hull as a calculated or validated engineering result.
