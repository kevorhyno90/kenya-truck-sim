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
        public Material matWhiteLine;
        public Material matYellowLine;
        public Material matCurb;
        public Material matTerrain;
        public Material matWater;
        public Material matSgrRail;
        public Material matSignGreen;
        public Material matSteel;

        [Header("City Architecture Materials")]
        public Material matSkyscraperGlass;
        public Material matOfficeFacade;
        public Material matStationConcrete;
        public Material matPlasterWarm;
        public Material matPlasterCream;
        public Material matMabatiRoof;
        public Material matCoralStone;
        public Material matTusksWhite;
        public Material matCraneRed;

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

        [Header("Real Kenyan Trees")]
        public GameObject treeAcacia;
        public GameObject treeBaobab;
        public GameObject treeJacaranda;
        public GameObject treePalm;
        public GameObject treePine;
        public GameObject treeRainforest;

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
