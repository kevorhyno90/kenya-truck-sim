using UnityEngine;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// Serialized build-safe bank of Kenyan PBR materials, 3D architecture GLBs, real trees,
    /// wildlife, AI traffic models, and 3D people referenced by KenyaRealWorldTileStreamer.
    /// Populated at scene build time by KenyaRealWorldSceneBuilder so Windows builds include everything.
    /// </summary>
    public sealed class KenyaRealWorldAssetBank : MonoBehaviour
    {
        [Header("Road & Terrain Materials")]
        public Material matTarmac;
        public Material matMurram;
        public Material matCabroSidewalk;
        public Material matViaductConcrete;
        public Material matWhiteLine;
        public Material matYellowLine;
        public Material matCurb;
        public Material matTerrain;
        public Material matWater;
        public Material matSgrRail;
        public Material matSignGreen;
        public Material matStreetSignBlue;
        public Material matExpresswayCanopy;
        public Material matSteel;

        [Header("City Architecture Materials")]
        public Material matSkyscraperGlass;
        public Material matDarkGlassTower;
        public Material matOfficeFacade;
        public Material matStationConcrete;
        public Material matPlasterWarm;
        public Material matPlasterCream;
        public Material matPlasterTerracotta;
        public Material matMabatiRoof;
        public Material matMabatiBlueGreen;
        public Material matRoofTileRed;
        public Material matDarkMetalTrim;
        public Material matGlassEmissive;
        public Material matCanopyAccent;
        public Material matCoralStone;
        public Material matTusksWhite;
        public Material matCraneRed;

        [Header("Streetlights, Traffic Signals & Roundabout Decorations")]
        public Material matLampGlowWarm;
        public Material matSignalRed;
        public Material matSignalAmber;
        public Material matSignalGreen;
        public Material matRoundaboutGrass;
        public Material matBlackKerb;
        public Material matFlowerMagenta;
        public Material matFlowerGold;
        public Material matKenyanFlagBlack;
        public Material matKenyanFlagRed;
        public Material matKenyanFlagGreen;

        [Header("Kenyan Buildings & Infrastructure Prefabs")]
        public GameObject prefabBusTerminal;
        public GameObject prefabBusStage;
        public GameObject prefabHighwayHotel;
        public GameObject prefabPetrolStation;
        public GameObject prefabPlaza3Story;
        public GameObject prefabShopDuka;
        public GameObject prefabMarketCluster;
        public GameObject prefabSchoolCompound;
        public GameObject prefabFootbridge;
        public GameObject prefabGuardrail;
        public GameObject prefabRoundaboutMonument;

        [Header("Real Kenyan Trees & Natural Ground Props")]
        public GameObject treeAcacia;
        public GameObject treeBaobab;
        public GameObject treeJacaranda;
        public GameObject treePalm;
        public GameObject treePine;
        public GameObject treeRainforest;
        public GameObject propGrassTuft;
        public GameObject propRiftBoulder;

        [Header("Kenyan Wildlife (Tsavo / Rift / Nairobi NP)")]
        public GameObject wildlifeElephant;
        public GameObject wildlifeGiraffe;
        public GameObject wildlifeZebra;

        [Header("Living Kenyan AI Traffic")]
        public GameObject[] highwayTrafficPrefabs;
        public GameObject prefabTukTuk;
        public GameObject prefabBodaBoda;

        [Header("3D Kenyan Pedestrians")]
        public GameObject[] peoplePrefabs;
    }
}
