namespace BlindDriver.Game
{
    // Story, tips and funny lines (Egyptian Arabic). One arc: bring the wedding cake to a friend's wedding across 12 places.
    public static class Story
    {
        public struct Chapter { public string place, title, story, tip; public Chapter(string p, string t, string s, string tp) { place = p; title = t; story = s; tip = tp; } }

        public static readonly Chapter[] Chapters = {
            new Chapter("القاهرة", "بداية المشوار", "صاحبكم هيتجوز النهارده في آخر الدنيا، والتورتة معاكم في الشنطة. لو وقعت يبقى الفرح باظ. يلا من وسط البلد!", "اللي شايف الطريق يقول لصاحبه يدوس ولا يفرمل. الكلام ده كل اللعبة."),
            new Chapter("الصحراء", "طريق الجمال", "خرجتوا من القاهرة على الطريق الصحراوي. الجمال هنا ماشية براحتها ومش بتعرف إشارات.", "الجمل بيعدي فجأة. فرمل بدري وماتصرخش."),
            new Chapter("جبال الألب", "اللف والدوران", "الطريق ضاق وبقى لف ودوران، والتورتة بتتهز. اللي ماسك الدريكسيون: ركز!", "قول لصاحبك الكيرف جاي يمين ولا شمال قبلها بتلات ثواني."),
            new Chapter("الريف", "الغيطان", "طريق ترابي بين الغيطان. الخرفان والبقر ليهم الأولوية، والفلاح ماشي بالجرار قدامكم.", "الحيوانات بتعدي في الطريق. الأحسن تهدّوا."),
            new Chapter("الغابة", "الغابة", "الشجر كتير والضل كتير، والرؤية قليلة. حاجة قفزت قدام العربية. ماتسألوش.", "الطريق فيه ضلمة. الدريكسيون هو عينك."),
            new Chapter("الممر الجبلي", "ممر الخطر", "فوق الجبل، الطريق ضيق جدا وعلى الجنب وادي. التورتة بتبص عليكم بقلق.", "ماتسرعش. الجنب مفيهوش رجوع."),
            new Chapter("البلد القديمة", "الحارات الضيقة", "دخلتوا حارة قديمة. الباعة والعربيات والعيال في كل حتة، والطريق عرضه بالعافية.", "الحارة ضيقة. السواق يقول لصاحبه يهدّي قبل كل لفة."),
            new Chapter("الساحل", "الغروب", "الشمس بتغرب على البحر. حلو قوي، بس طريق الساحل فيه رمل وعربيات شغالة قدام.", "في الرمل العربية بتتزحلق. فرمل بدري."),
            new Chapter("المدينة بالليل", "نور المدينة", "الليل نزل. الأنوار والعربيات في كل ناحية، والكل مستعجل، حتى انتوا.", "الأنوار بتضلل. اسمعوا بعض أكتر ما بتتفرجوا."),
            new Chapter("أرض النار", "البركان", "الطريق على جنب بركان. الصخور واقعة، والأرض سخنة، والتورتة بتدوب.", "الصخور في نص الطريق. اللي شايف يقول يمين ولا شمال بسرعة."),
            new Chapter("الطريق المتلج", "الجليد", "التلج غطى الطريق. العربية بتتزحلق، والفرامل مش زي ما انت متعود.", "الفرامل في التلج بتحتاج وقت. فرمل بدري جدا."),
            new Chapter("الليلة الأخيرة", "الفرح", "آخر لفة. الفرح قدام عينكم والتورتة لسه سليمة. كل الطرق اتجمعت في طريق واحد. ماتبوظوهاش دلوقتي!", "ده آخر طريق. كل اللي اتعلمتوه هنا.")
        };

        // car per chapter (indexes into CarVisual.Vehicles) and its Arabic name
        static readonly int[] chapterCar = { 0, 1, 6, 3, 1, 5, 2, 4, 0, 3, 6, 4 };
        public static int VehicleFor(int ch) { return chapterCar[ch < 0 ? 0 : (ch >= chapterCar.Length ? chapterCar.Length - 1 : ch)]; }
        public static string VehicleName(int veh)
        {
            switch (veh) { case 0: return "تاكسي"; case 1: return "بيك أب مرفوع"; case 2: return "عربية بوليس"; case 3: return "لوري"; case 4: return "رودستر مكشوفة"; case 5: return "عربية مطافي"; case 6: return "بيك أب كلاسيك"; case 15: return "جرار"; default: return "عربية"; }
        }

        public static Chapter Get(int i) { return Chapters[i < 0 ? 0 : (i >= Chapters.Length ? Chapters.Length - 1 : i)]; }

        static readonly string[] crashLines = { "خبطنا!!", "آه!! التورتة!", "مين اللي قال يمين؟", "ده كان طريق ولا ملعب؟", "ماتزعلش، الحيطة اللي غلطانة", "كنا فاكرينه مش هيبقى هنا", "استنى، ده كان مكانه من الأول؟" };
        public static string CrashLine(int n) { return crashLines[((n % crashLines.Length) + crashLines.Length) % crashLines.Length]; }

        static readonly string[] talkLines = {
            "يا سواق: وصف الطريق لصاحبك كأنك معلق كورة!",
            "يا بنزين: قول للسواق نكتة قبل أول لفة جاية",
            "تحدي: السواق يتكلم بصوت مسرحي لحد الكوبري الجاي",
            "اتفقوا على اسم للعربية دلوقتي!",
            "يا فرامل: اصرخ 'وحوووش' كل ما تدوس بنزين",
            "السواق: قول لصاحبك أنت شايف إيه بالظبط، بس من غير ما تقول كلمة يمين أو شمال",
            "التورتة بتبصلكم من ورا وهي زعلانة، طمنوها!",
            "مين فيكم هيقول اسم الفرح الأول؟"
        };
        public static string TalkLine(int n) { return talkLines[((n % talkLines.Length) + talkLines.Length) % talkLines.Length]; }

        static readonly string[] swapLines = { "تبديل!! دلوقتي انت اللي بتبص", "غيرتوا الأدوار! الدور عليك", "تبديل الأدوار!! ماتتلغبطش", "الكراسي اتبدلت!! يلا" };
        public static string SwapLine(int n) { return swapLines[((n % swapLines.Length) + swapLines.Length) % swapLines.Length]; }

        public static string ResultLine(int stars, int ch)
        {
            if (stars >= 3) return ch >= 11 ? "وصلتوا الفرح والتورتة سليمة! ده كان تعاون بجد" : "تعاون ممتاز!! مفيش خدش في التورتة";
            if (stars == 2) return "كويس قوي، بس التورتة اتهزت شوية";
            return "وصلتوا... والتورتة شكلها اتبهدل. المهم وصلتوا";
        }
    }
}
