using UnityEngine;

namespace BlindDriver.Game
{
    // Look of each of the 12 chapters. Textures: ambientCG (CC0).
    public class Theme
    {
        public string place;       // Arabic place name
        public string road, ground;
        public Color roadTint, groundTint, sky, ambient, obstacle, checkpoint, fog;
        public float fogDensity;
        public int props;          // 0 buildings 1 palms/cacti 2 pines 3 trees 4 rocks 5 lamps+houses
        public Color propA, propB;
        public bool snow;

        static Color C(float r, float g, float b) { return new Color(r, g, b); }

        public static Theme Get(int i)
        {
            switch (i % 12)
            {
                case 0: return new Theme { place = "القاهرة", road = "PH_asphalt", ground = "PH_concrete", roadTint = C(1.1f,1.1f,1.1f), groundTint = C(2.0f,1.9f,1.8f), sky = C(.62f,.78f,.95f), ambient = C(.6f,.62f,.7f), obstacle = C(.9f,.2f,.1f), checkpoint = C(1f,.85f,.1f), fog = C(.75f,.82f,.9f), fogDensity = .004f, props = 0, propA = C(.85f,.78f,.62f), propB = C(.7f,.62f,.5f) };
                case 1: return new Theme { place = "الصحراء الغربية", road = "PH_asphalt", ground = "PH_sand", roadTint = C(1.1f,1.1f,1.1f), groundTint = C(1.7f,1.5f,1.2f), sky = C(.86f,.88f,.92f), ambient = C(.75f,.65f,.5f), obstacle = C(.15f,.5f,.2f), checkpoint = C(1f,.55f,.1f), fog = C(.92f,.85f,.72f), fogDensity = .006f, props = 1, propA = C(.2f,.5f,.2f), propB = C(.55f,.4f,.25f) };
                case 2: return new Theme { place = "جبال الألب", road = "PH_asphalt", ground = "PH_snow", roadTint = C(1f,1f,1.05f), groundTint = C(1.1f,1.15f,1.25f), sky = C(.7f,.78f,.9f), ambient = C(.75f,.8f,.9f), obstacle = C(.9f,.35f,.1f), checkpoint = C(.2f,.5f,.9f), fog = C(.85f,.9f,.96f), fogDensity = .007f, props = 2, propA = C(.12f,.35f,.2f), propB = C(.95f,.97f,1f), snow = true };
                case 3: return new Theme { place = "ريف أخضر", road = "PH_asphalt", ground = "PH_grass", roadTint = C(1.1f,1.1f,1.1f), groundTint = C(1.5f,1.8f,1.2f), sky = C(.55f,.75f,.98f), ambient = C(.6f,.65f,.7f), obstacle = C(.95f,.45f,.05f), checkpoint = C(1f,.9f,.2f), fog = C(.78f,.88f,.95f), fogDensity = .004f, props = 3, propA = C(.25f,.55f,.2f), propB = C(.4f,.28f,.15f) };
                case 4: return new Theme { place = "الغابة", road = "PH_asphalt", ground = "PH_grass2", roadTint = C(.9f,.9f,.9f), groundTint = C(0.78f,0.95f,0.66f), sky = C(.5f,.68f,.8f), ambient = C(.5f,.6f,.55f), obstacle = C(.9f,.5f,.1f), checkpoint = C(.3f,.9f,.4f), fog = C(.6f,.72f,.68f), fogDensity = .009f, props = 2, propA = C(.1f,.3f,.15f), propB = C(.3f,.2f,.1f) };
                case 5: return new Theme { place = "الممر الجبلي", road = "PH_asphalt", ground = "Gravel023", roadTint = C(1f,1f,1f), groundTint = C(0.95f,0.84f,0.72f), sky = C(.6f,.7f,.82f), ambient = C(.55f,.58f,.65f), obstacle = C(.95f,.8f,.1f), checkpoint = C(.9f,.3f,.2f), fog = C(.7f,.75f,.82f), fogDensity = .007f, props = 4, propA = C(.45f,.42f,.4f), propB = C(.55f,.5f,.45f) };
                case 6: return new Theme { place = "البلد القديمة", road = "PH_cobble", ground = "PavingStones070", roadTint = C(1.2f,1.15f,1.1f), groundTint = C(1.1f,1.0f,.9f), sky = C(.8f,.8f,.88f), ambient = C(.65f,.62f,.62f), obstacle = C(.8f,.15f,.15f), checkpoint = C(.95f,.75f,.2f), fog = C(.82f,.82f,.88f), fogDensity = .006f, props = 5, propA = C(.8f,.7f,.55f), propB = C(.6f,.35f,.25f) };
                case 7: return new Theme { place = "الساحل وقت الغروب", road = "PH_asphalt", ground = "PH_sand", roadTint = C(1f,.9f,.85f), groundTint = C(1.25f,1.1f,0.85f), sky = C(.95f,.6f,.35f), ambient = C(.85f,.6f,.45f), obstacle = C(.2f,.4f,.9f), checkpoint = C(1f,.9f,.3f), fog = C(.95f,.65f,.45f), fogDensity = .007f, props = 1, propA = C(.2f,.4f,.2f), propB = C(.5f,.33f,.2f) };
                case 8: return new Theme { place = "مدينة بالليل", road = "PH_asphalt", ground = "PH_concrete", roadTint = C(1.0f,1.0f,1.2f), groundTint = C(.62f,.68f,.9f), sky = C(.05f,.07f,.16f), ambient = C(.4f,.42f,.6f), obstacle = C(1f,.4f,.1f), checkpoint = C(.3f,.8f,1f), fog = C(.06f,.08f,.18f), fogDensity = .012f, props = 0, propA = C(.25f,.28f,.4f), propB = C(.9f,.85f,.5f) };
                case 9: return new Theme { place = "أرض البركان", road = "PH_asphalt", ground = "PH_burnt", roadTint = C(3.2f,3.0f,2.8f), groundTint = C(1.25f,.65f,.5f), sky = C(.5f,.2f,.15f), ambient = C(.8f,.45f,.35f), obstacle = C(.2f,.9f,.9f), checkpoint = C(1f,.9f,.2f), fog = C(.55f,.25f,.18f), fogDensity = .01f, props = 4, propA = C(.25f,.12f,.1f), propB = C(.9f,.3f,.1f) };
                case 10: return new Theme { place = "الطريق المتجمد", road = "PH_asphalt", ground = "PH_snow", roadTint = C(.8f,.9f,1.1f), groundTint = C(1.02f,1.08f,1.28f), sky = C(.8f,.9f,1f), ambient = C(.8f,.88f,1f), obstacle = C(.9f,.2f,.2f), checkpoint = C(.1f,.4f,.95f), fog = C(.9f,.95f,1f), fogDensity = .01f, props = 2, propA = C(.15f,.4f,.3f), propB = C(.95f,.98f,1f), snow = true };
                default: return new Theme { place = "طريق النهاية", road = "Asphalt026C", ground = "Ground054", roadTint = C(.85f,.8f,1f), groundTint = C(.78f,.66f,.82f), sky = C(.12f,.06f,.25f), ambient = C(.62f,.58f,.78f), obstacle = C(1f,.25f,.7f), checkpoint = C(.6f,.4f,1f), fog = C(.14f,.07f,.28f), fogDensity = .011f, props = 5, propA = C(.5f,.52f,.6f), propB = C(.95f,.8f,.55f) };
            }
        }
    }
}
