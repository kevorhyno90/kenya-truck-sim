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
# City landmarks (P3 builds these; the map shows them at city zoom)
# ---------------------------------------------------------------------------
LANDMARKS = [
    # Nairobi
    ("KICC", "Nairobi", (-1.2884, 36.8233)),
    ("Parliament Buildings", "Nairobi", (-1.2893, 36.8195)),
    ("Nairobi City Hall", "Nairobi", (-1.2857, 36.8200)),
    ("Times Tower", "Nairobi", (-1.2904, 36.8208)),
    ("Teleposta Towers", "Nairobi", (-1.2856, 36.8185)),
    ("Hilton Nairobi", "Nairobi", (-1.2842, 36.8229)),
    ("Kenya National Archives", "Nairobi", (-1.2847, 36.8259)),
    ("Jamia Mosque", "Nairobi", (-1.2833, 36.8203)),
    ("Holy Family Minor Basilica", "Nairobi", (-1.2858, 36.8167)),
    ("Nairobi Railway Station", "Nairobi", (-1.2905, 36.8283)),
    ("Uhuru Park", "Nairobi", (-1.2900, 36.8160)),
    ("Central Park", "Nairobi", (-1.2830, 36.8150)),
    ("Nyayo National Stadium", "Nairobi", (-1.3040, 36.8252)),
    ("University of Nairobi", "Nairobi", (-1.2797, 36.8165)),
    ("Upper Hill Towers", "Nairobi", (-1.2975, 36.8105)),
    ("Kenyatta National Hospital", "Nairobi", (-1.3011, 36.8073)),
    ("Westlands", "Nairobi", (-1.2630, 36.8030)),
    ("Gikomba Market", "Nairobi", (-1.2830, 36.8390)),
    ("Industrial Area", "Nairobi", (-1.3070, 36.8550)),
    ("JKIA Airport", "Nairobi", (-1.3192, 36.9278)),
    ("Nairobi National Park Main Gate", "Nairobi", (-1.3465, 36.8085)),
    # Mombasa
    ("Moi Avenue Tusks", "Mombasa", (-4.0623, 39.6710)),
    ("Fort Jesus", "Mombasa", (-4.0628, 39.6794)),
    ("Mombasa Old Town", "Mombasa", (-4.0610, 39.6780)),
    ("Likoni Ferry", "Mombasa", (-4.0745, 39.6625)),
    ("Nyali Bridge", "Mombasa", (-4.0425, 39.6860)),
    ("Makupa Causeway", "Mombasa", (-4.0450, 39.6460)),
    ("Kilindini Port", "Mombasa", (-4.0480, 39.6330)),
    ("SGR Mombasa Terminus (Miritini)", "Mombasa", (-3.9955, 39.5874)),
    ("Moi International Airport", "Mombasa", (-4.0348, 39.5942)),
    ("Mama Ngina Waterfront", "Mombasa", (-4.0730, 39.6760)),
    ("Nyali Beach", "Mombasa", (-4.0350, 39.7200)),
    ("Bamburi", "Mombasa", (-3.9970, 39.7200)),
    # Other cities
    ("Kisumu Port & Lakefront", "Kisumu", (-0.0985, 34.7480)),
    ("Kibuye Market", "Kisumu", (-0.0880, 34.7720)),
    ("Lake Nakuru National Park Gate", "Nakuru", (-0.3060, 36.0820)),
    ("Menengai Crater", "Nakuru", (-0.2000, 36.0700)),
    ("Eldoret Airport", "Eldoret", (0.4045, 35.2389)),
]
