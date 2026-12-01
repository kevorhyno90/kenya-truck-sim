"""
Curated real-Kenya knowledge layered on top of OpenStreetMap.

Everything here is hand-picked so the game matches how Kenya actually works:
- Full bus TERMINALS exist only in major towns (not every trading centre).
- Highway hotels/stopovers, weighbridges and truck stops are the real, well-known ones.
- Landmark coordinates are approximate (+/- ~100 m); P3 snaps them to the real OSM street grid.

Coordinates are (lat, lon) in WGS84.
"""

# ---------------------------------------------------------------------------
# Settlement tiers. Names must match OSM `name` (case-insensitive); aliases allowed.
# ---------------------------------------------------------------------------
MAJOR_CITIES = ["Nairobi", "Mombasa", "Kisumu", "Nakuru", "Eldoret"]

# County capitals + large towns that behave as regional hubs.
REGIONAL_TOWNS = [
    "Thika", "Machakos", "Nyeri", "Meru", "Embu", "Kitui", "Garissa", "Isiolo", "Nanyuki",
    "Naivasha", "Kericho", "Kisii", "Kakamega", "Bungoma", "Busia", "Kitale", "Malindi",
    "Kilifi", "Voi", "Narok", "Bomet", "Migori", "Homa Bay", "Siaya", "Kapsabet", "Iten",
    "Kabarnet", "Nyahururu", "Murang'a", "Kerugoya", "Chuka", "Kiambu", "Ruiru", "Kitengela",
    "Athi River", "Kajiado", "Wote", "Lodwar", "Marsabit", "Moyale", "Wajir", "Mandera",
    "Lamu", "Hola", "Kwale", "Ukunda", "Mtwapa", "Nyamira", "Webuye", "Maralal",
    "Kapenguria", "Mumias", "Ol Kalou", "Mwatate", "Taveta", "Namanga", "Malaba",
    "Mbale", "Eldama Ravine", "Molo", "Gilgil", "Limuru", "Karatina", "Mwingi",
]

# Magnification lenses (ETS2-style variable scale). Countryside is 1:20 (0.05).
# k = extra linear scale at the lens centre; r0 = real-metre radius of the lens core.
# Only major cities & terminal hubs get lenses so inter-city countryside stays strictly ~1:20!
COUNTRY_SCALE = 1.0 / 20.0
LENS_OVERRIDES = {
    # name: list of (k, r0) lenses stacked at the city centre
    "Nairobi": [(0.15, 4500.0), (0.50, 1400.0)],   # CBD ~1:1.4, inner metro ~1:5
    "Mombasa": [(0.12, 4200.0), (0.42, 2100.0)],   # Mombasa Island ~1:1.7
}
LENS_BY_TIER = {
    0: [(0.22, 1800.0)],  # Kisumu, Nakuru, Eldoret ~1:3.7
    1: [(0.12, 950.0)],   # Terminal regional hubs only ~1:5.8
}

# Some cities' CBDs are offset from the OSM place node; lens centre override (lat, lon).
LENS_CENTRE_OVERRIDES = {
    "Nairobi": (-1.2864, 36.8222),
    "Mombasa": (-4.0600, 39.6650),
}

# ---------------------------------------------------------------------------
# Bus station hierarchy
# ---------------------------------------------------------------------------
# Full terminals (bays, booking offices, luggage, long-distance coaches). Order = priority.
TERMINALS = [
    ("Nairobi",  "Machakos Country Bus Station",       (-1.2866, 36.8337)),
    ("Nairobi",  "River Road / Accra Road Coach Offices", (-1.2830, 36.8290)),
    ("Mombasa",  "Mwembe Tayari / Abdel Nasser Coach Terminus", (-4.0548, 39.6690)),
    ("Kisumu",   "Kisumu Bus Park", None),
    ("Nakuru",   "Nakuru Main Stage", None),
    ("Eldoret",  "Eldoret Main Stage", None),
    ("Thika",    "Thika Bus Terminus", None),
    ("Nyeri",    "Nyeri Bus Park", None),
    ("Meru",     "Meru Bus Park", None),
    ("Kisii",    "Kisii Bus Park", None),
    ("Kakamega", "Kakamega Bus Park", None),
    ("Kitale",   "Kitale Bus Park", None),
    ("Malindi",  "Malindi Bus Terminus", None),
    ("Garissa",  "Garissa Bus Park", None),
    ("Busia",    "Busia Border Bus Park", None),
]
TERMINAL_MIN_SPACING_KM = 35.0   # real km between terminals in different cities
STAGE_MIN_SPACING_KM = 15.0      # town stages (shelter + lay-by)
PICKUP_MIN_SPACING_KM = 8.0      # painted roadside pick-up bays at trading centres
TRADING_CENTRE_MAX_ROAD_DIST_M = 450.0

# ---------------------------------------------------------------------------
# Real highway stopovers, weighbridges, truck stops, viewpoints
# ---------------------------------------------------------------------------
HOTELS = [
    ("Tsavo Inn, Mtito Andei",          (-2.6892, 38.1676)),
    ("Makindu Sikh Temple (Gurdwara)",  (-2.2786, 37.8255)),
    ("Voi Highway Hotels",              (-3.3955, 38.5640)),
    ("Naivasha Highway Hotels",         (-0.7160, 36.4320)),
    ("Kericho Tea Hotel",               (-0.3700, 35.2810)),
    ("Nakuru Highway Hotels",           (-0.2900, 36.0690)),
    ("Kibwezi Highway Stopover",        (-2.4180, 37.9660)),
    ("Emali Highway Stopover",          (-2.0830, 37.4680)),
]
WEIGHBRIDGES = [
    ("Athi River Weighbridge (A109)",   (-1.4455, 36.9875)),
    ("Mariakani Weighbridge (A109)",    (-3.8590, 39.4690)),
    ("Gilgil Weighbridge (A104)",       (-0.4790, 36.3020)),
    ("Webuye Weighbridge (A104)",       (0.6030, 34.7840)),
    ("Busia Weighbridge (A104)",        (0.4640, 34.1210)),
    ("Juja Weighbridge (A2)",           (-1.1010, 37.0050)),
    ("Isinya Weighbridge (A104 south)", (-1.6780, 36.8400)),
]
TRUCK_STOPS = [
    ("Mlolongo Truck Stop",   (-1.3930, 36.9410)),
    ("Salgaa Truck Stop",     (-0.2150, 35.8600)),
    ("Maungu Truck Stop",     (-3.5580, 38.7480)),
    ("Malaba Border Yard",    (0.6370, 34.2780)),
    ("Mai Mahiu Truck Stop",  (-1.0130, 36.5870)),
    ("Mtito Andei Truck Stop", (-2.6870, 38.1640)),
]
VIEWPOINTS = [
    ("Great Rift Valley Viewpoint", (-0.9980, 36.6000)),
]
AIRPORTS = [
    ("Jomo Kenyatta International Airport (NBO)", "Nairobi", (-1.3192, 36.9278)),
    ("Wilson Airport (WIL)", "Nairobi", (-1.3217, 36.8148)),
    ("Moi International Airport (MBA)", "Mombasa", (-4.0348, 39.5942)),
    ("Kisumu International Airport (KIS)", "Kisumu", (-0.0861, 34.7289)),
    ("Eldoret International Airport (EDL)", "Eldoret", (0.4045, 35.2389)),
    ("Malindi Airport (MYD)", "Malindi", (-3.2293, 40.1017)),
    ("Ukunda / Diani Airport (UKA)", "Kwale", (-4.2968, 39.5714)),
    ("Manda / Lamu Airport (LAU)", "Lamu", (-2.2524, 40.9131)),
    ("Isiolo International Airport", "Isiolo", (0.3396, 37.5890)),
    ("Lodwar Airport (LOK)", "Turkana", (3.1220, 35.6087)),
    ("Wajir Airport (WJR)", "Wajir", (1.7332, 40.0916)),
]

# ---------------------------------------------------------------------------
# City landmarks, districts & expressway toll plazas (real GPS coordinates!)
# ---------------------------------------------------------------------------
LANDMARKS = [
    # Nairobi CBD & Inner Metro
    ("KICC", "Nairobi CBD", (-1.2884, 36.8233)),
    ("Parliament Buildings", "Nairobi CBD", (-1.2893, 36.8195)),
    ("Nairobi City Hall", "Nairobi CBD", (-1.2857, 36.8200)),
    ("Times Tower (KRA)", "Nairobi CBD", (-1.2904, 36.8208)),
    ("Teleposta Towers", "Nairobi CBD", (-1.2856, 36.8185)),
    ("Hilton Nairobi", "Nairobi CBD", (-1.2842, 36.8229)),
    ("Kenya National Archives", "Nairobi CBD", (-1.2847, 36.8259)),
    ("Jamia Mosque", "Nairobi CBD", (-1.2833, 36.8203)),
    ("Holy Family Minor Basilica", "Nairobi CBD", (-1.2858, 36.8167)),
    ("Nairobi Railway Station", "Nairobi CBD", (-1.2905, 36.8283)),
    ("Uhuru Park", "Nairobi CBD", (-1.2900, 36.8152)),
    ("Central Park", "Nairobi CBD", (-1.2830, 36.8150)),
    ("Nyayo National Stadium", "Nairobi — Mombasa Rd", (-1.3040, 36.8252)),
    ("University of Nairobi", "Nairobi CBD", (-1.2797, 36.8165)),
    ("Britam Tower", "Upper Hill, Nairobi", (-1.2998, 36.8130)),
    ("UAP Old Mutual Tower", "Upper Hill, Nairobi", (-1.2975, 36.8115)),
    ("Kenyatta National Hospital", "Upper Hill, Nairobi", (-1.3011, 36.8073)),
    ("Museum Hill Interchange", "Nairobi Expressway", (-1.2742, 36.8128)),
    ("GTC Towers Westlands", "Westlands, Nairobi", (-1.2672, 36.8065)),
    ("Westlands Business District", "Westlands, Nairobi", (-1.2630, 36.8030)),
    ("Westlands Toll Plaza", "Nairobi Expressway", (-1.2646, 36.8012)),
    ("Haile Selassie Expressway Exit", "Nairobi Expressway", (-1.2924, 36.8178)),
    ("Capital Centre Mall", "Mombasa Rd, Nairobi", (-1.3125, 36.8295)),
    ("Nextgen Mall", "Mombasa Rd, Nairobi", (-1.3178, 36.8365)),
    ("JKIA Expressway Toll Plaza", "Nairobi Expressway", (-1.3302, 36.8850)),
    ("Mlolongo Expressway Toll Plaza", "Nairobi Expressway", (-1.3990, 36.9425)),
    ("Gikomba Market", "Nairobi East", (-1.2830, 36.8390)),
    ("Industrial Area", "Nairobi South", (-1.3070, 36.8550)),
    ("JKIA International Airport", "Embakasi, Nairobi", (-1.3192, 36.9278)),
    ("Nairobi National Park Main Gate", "Langata, Nairobi", (-1.3465, 36.8085)),
    ("Kasarani National Stadium", "Thika Rd, Nairobi", (-1.2292, 36.8906)),
    ("Garden City Mall", "Thika Rd, Nairobi", (-1.2255, 36.8788)),
    ("Muthaiga Roundabout", "Thika Rd, Nairobi", (-1.2570, 36.8435)),
    ("Ngara Commercial District", "Nairobi", (-1.2748, 36.8260)),
    ("Kilimani District", "Nairobi West", (-1.2905, 36.7875)),
    ("Karen Roundabout", "Nairobi South-West", (-1.3260, 36.7060)),
    # Mombasa Island & Coast
    ("Moi Avenue Tusks", "Mombasa CBD", (-4.0623, 39.6710)),
    ("Fort Jesus Museum", "Mombasa Old Town", (-4.0628, 39.6794)),
    ("Mombasa Old Town", "Mombasa Island", (-4.0610, 39.6780)),
    ("Likoni Ferry Terminal", "Mombasa South", (-4.0745, 39.6625)),
    ("Nyali Bridge", "Mombasa — Nyali", (-4.0425, 39.6860)),
    ("Makupa Bridge", "Mombasa — Changamwe", (-4.0450, 39.6460)),
    ("Kilindini Port (KPA)", "Mombasa West", (-4.0480, 39.6330)),
    ("SGR Mombasa Terminus (Miritini)", "Miritini, Mombasa", (-3.9955, 39.5874)),
    ("Moi International Airport", "Changamwe, Mombasa", (-4.0348, 39.5942)),
    ("Mama Ngina Waterfront", "Mombasa Island", (-4.0730, 39.6760)),
    ("Kongowea Market", "Nyali, Mombasa", (-4.0420, 39.6920)),
    ("Nyali Beach & Centre", "North Coast, Mombasa", (-4.0350, 39.7180)),
    ("Bamburi Beach", "North Coast, Mombasa", (-3.9970, 39.7200)),
    ("Changamwe Industrial Hub", "Mombasa Mainland", (-4.0270, 39.6220)),
    ("Vasco da Gama Pillar", "Malindi Coast", (-3.2236, 40.1296)),
    # Major Cities & Regional Identity
    ("Kisumu Port & Lakefront", "Kisumu City", (-0.0985, 34.7480)),
    ("Kibuye Market", "Kisumu City", (-0.0880, 34.7720)),
    ("Mega City Mall Kisumu", "Kisumu City", (-0.1065, 34.7705)),
    ("Lake Nakuru National Park Gate", "Nakuru City", (-0.3060, 36.0820)),
    ("Menengai Crater", "Nakuru City", (-0.2000, 36.0700)),
    ("Westside Mall Nakuru", "Nakuru City", (-0.2830, 36.0660)),
    ("Eldoret Rupa's Mall", "Eldoret City", (0.5145, 35.2915)),
    ("Eldoret International Airport", "Eldoret", (0.4045, 35.2389)),
    ("Kericho Emerald Tea Estates", "Kericho Highlands", (-0.3650, 35.2720)),
    ("Del Monte Pineapple Plantations", "Thika A2 Corridor", (-1.0150, 37.0900)),
    ("Naivasha Flower Farms", "Lake Naivasha", (-0.7550, 36.4250)),
    ("Tsavo East Main Gate", "Voi — Mombasa Rd", (-3.3750, 38.5750)),
]

# ---------------------------------------------------------------------------
# Curated iconic roundabout names (applied when an OSM roundabout is unnamed or has only a road name)
# Format: (canonical_name, lat, lon, max_match_m, tier_override)
# tier: 0 = Major Iconic Monument Roundabout, 1 = City/Town Landscaped Roundabout, 2 = Compact Planter
# ---------------------------------------------------------------------------
ICONIC_ROUNDABOUTS = [
    ("Globe Cinema Roundabout",         -1.2786, 36.8212, 180.0, 0),
    ("Kenyatta Ave / Uhuru Hwy Roundabout", -1.2866, 36.8173, 140.0, 0),
    ("University Way Roundabout",       -1.2817, 36.8150, 140.0, 0),
    ("Haile Selassie Roundabout",       -1.2927, 36.8204, 140.0, 0),
    ("Nyayo Stadium Roundabout",        -1.3049, 36.8265, 160.0, 0),
    ("Bunyala Roundabout",              -1.2999, 36.8241, 160.0, 0),
    ("Railways / Haile Selassie Roundabout", -1.2892, 36.8275, 140.0, 0),
    ("City Hall / Parliament Roundabout", -1.2881, 36.8199, 110.0, 0),
    ("Times Tower Roundabout",          -1.2906, 36.8212, 100.0, 1),
    ("Harambee / Moi Ave Roundabout",   -1.2867, 36.8227, 100.0, 1),
    ("City Stadium Roundabout",         -1.2919, 36.8410, 160.0, 0),
    ("Kariokor Roundabout",             -1.2807, 36.8322, 160.0, 0),
    ("Ngara / Racecourse Roundabout",   -1.2857, 36.8323, 130.0, 1),
    ("Sarit Centre Roundabout",         -1.2618, 36.8034, 150.0, 0),
    ("City Mortuary Roundabout",        -1.2980, 36.8029, 150.0, 0),
    ("Lusaka Road Roundabout",          -1.2997, 36.8369, 150.0, 0),
    ("Madaraka Roundabout",             -1.3071, 36.8197, 150.0, 1),
    ("Muthaiga Roundabout",             -1.2620, 36.8400, 180.0, 0),
    ("Kilimani Roundabout",             -1.2833, 36.7856, 150.0, 1),
    ("Upper Hill / Mara Rd Roundabout", -1.2983, 36.8132, 140.0, 1),
    ("M.P. Shah Roundabout",            -1.2649, 36.8117, 140.0, 1),
    ("Makupa Circus",                   -4.0411, 39.6574, 180.0, 0),
    ("Moi Ave / Kilindini Roundabout",  -4.0597, 39.6508, 180.0, 0),
    ("Jomo Kenyatta Ave Roundabout",    -4.0566, 39.6690, 180.0, 0),
    ("Changamwe Roundabout",            -4.0300, 39.6327, 180.0, 0),
    ("Treasury Square Roundabout",      -4.0643, 39.6784, 140.0, 0),
]

# ---------------------------------------------------------------------------
# Curated Kenyan Urban Architectural District Zones
# DistrictKind:
#   0 = CBDCore (High-rise & mid-rise corporate towers, banks, shop arcades)
#   1 = FinancialHighrise (Upper Hill / Westlands modern glass curtain towers)
#   2 = ResidentialApartments (Nairobi flats/apartments w/ balconies, Kentank water tanks, stone walls)
#   3 = SuburbanMaisonettes (Karen / Runda / Muthaiga / Lavington gated 2-story clay-tile houses)
#   4 = CommercialDense (Eastleigh / River Rd / Gikomba / Kariokor busy shops & mixed-use)
#   5 = IndustrialWarehouse (Industrial Area / Ruaraka / Changamwe go-downs & factories)
#   6 = CoastalSwahili (Mombasa Old Town / Island / Malindi / Lamu coral-stone & carved balconies)
#   7 = RegionalTown (County town commercial plazas, dukas & upcountry estates)
# Format: (name, city, kind, lat, lon, real_radius_km)
# ---------------------------------------------------------------------------
CURATED_DISTRICTS = [
    # Nairobi Core & Inner Districts (ordered by specificity)
    ("Nairobi CBD",           "Nairobi", 0, -1.2864, 36.8222, 1.35),
    ("Upper Hill",            "Nairobi", 1, -1.2985, 36.8135, 1.05),
    ("Westlands",             "Nairobi", 1, -1.2648, 36.8035, 1.45),
    ("River Road & Luthuli",  "Nairobi", 4, -1.2825, 36.8285, 0.55),
    ("Gikomba & Kamukunji",   "Nairobi", 4, -1.2838, 36.8390, 0.90),
    ("Eastleigh",             "Nairobi", 4, -1.2743, 36.8490, 1.50),
    ("Industrial Area",       "Nairobi", 5, -1.3075, 36.8540, 2.30),
    ("Ruaraka Industrial",    "Nairobi", 5, -1.2430, 36.8756, 1.40),
    ("Ngara",                 "Nairobi", 2, -1.2748, 36.8260, 0.95),
    ("Parklands",             "Nairobi", 2, -1.2630, 36.8115, 1.25),
    ("Pangani",               "Nairobi", 2, -1.2660, 36.8365, 1.00),
    ("Kilimani",              "Nairobi", 2, -1.2905, 36.7875, 1.85),
    ("Hurlingham",            "Nairobi", 2, -1.2914, 36.7953, 0.95),
    ("Kileleshwa",            "Nairobi", 2, -1.2767, 36.7879, 1.55),
    ("Nairobi West",          "Nairobi", 2, -1.3087, 36.8231, 1.05),
    ("Madaraka Estate",       "Nairobi", 2, -1.3075, 36.8165, 0.95),
    ("South B",               "Nairobi", 2, -1.3125, 36.8355, 1.25),
    ("South C",               "Nairobi", 2, -1.3188, 36.8278, 1.45),
    ("Buruburu Estate",       "Nairobi", 2, -1.2835, 36.8795, 1.70),
    ("Donholm",               "Nairobi", 2, -1.2992, 36.8887, 1.55),
    ("Embakasi",              "Nairobi", 2, -1.3195, 36.8950, 2.20),
    ("Kasarani",              "Nairobi", 2, -1.2204, 36.8927, 2.20),
    ("Roysambu",              "Nairobi", 2, -1.2188, 36.8867, 1.50),
    ("Zimmerman",             "Nairobi", 2, -1.2107, 36.8963, 1.35),
    ("Kawangware",            "Nairobi", 4, -1.2785, 36.7516, 1.50),
    ("Syokimau",              "Nairobi", 2, -1.3777, 36.9285, 2.20),
    ("Lavington",             "Nairobi", 3, -1.2780, 36.7685, 1.85),
    ("Karen",                 "Nairobi", 3, -1.3284, 36.7050, 4.20),
    ("Langata",               "Nairobi", 3, -1.3350, 36.7740, 2.50),
    ("Muthaiga",              "Nairobi", 3, -1.2520, 36.8320, 1.75),
    ("Gigiri",                "Nairobi", 3, -1.2325, 36.8073, 1.60),
    ("Runda",                 "Nairobi", 3, -1.2182, 36.8090, 2.10),
    ("Rosslyn & Nyari",       "Nairobi", 3, -1.2240, 36.7910, 1.80),
    ("Ridgeways",             "Nairobi", 3, -1.2248, 36.8433, 1.70),
    ("Garden Estate",         "Nairobi", 3, -1.2219, 36.8633, 1.50),
    # Mombasa & Coast
    ("Mombasa Old Town",      "Mombasa", 6, -4.0615, 39.6780, 0.85),
    ("Mombasa CBD",           "Mombasa", 6, -4.0600, 39.6650, 1.80),
    ("Nyali",                 "Mombasa", 6, -4.0350, 39.7120, 2.40),
    ("Bamburi",               "Mombasa", 6, -3.9970, 39.7200, 2.20),
    ("Changamwe Industrial",  "Mombasa", 5, -4.0270, 39.6220, 2.10),
    ("Kongowea",              "Mombasa", 4, -4.0420, 39.6920, 1.20),
    ("Malindi Town",          "Malindi", 6, -3.2192, 40.1169, 2.20),
    ("Kilifi Town",           "Kilifi",  6, -3.6305, 39.8499, 2.00),
    ("Lamu Old Town",         "Lamu",    6, -2.2696, 40.9006, 1.80),
    # Other Major Kenyan Cities
    ("Kisumu CBD",            "Kisumu",  7, -0.0917, 34.7680, 1.50),
    ("Milimani Kisumu",       "Kisumu",  3, -0.1080, 34.7560, 1.30),
    ("Kondele & Manyatta",    "Kisumu",  4, -0.0850, 34.7820, 1.60),
    ("Nakuru CBD",            "Nakuru",  7, -0.2833, 36.0667, 1.60),
    ("Milimani Nakuru",       "Nakuru",  3, -0.2680, 36.0620, 1.50),
    ("Eldoret CBD",           "Eldoret", 7,  0.5143, 35.2698, 1.60),
    ("Elgon View Eldoret",    "Eldoret", 3,  0.4970, 35.2760, 1.50),
]
