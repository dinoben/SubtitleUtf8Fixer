namespace SubtitleUtf8Fixer.Core;

public enum Script { Latin, Hebrew, Arabic, Cyrillic, Greek, Thai, Devanagari, Hangul, Japanese, Chinese }

/// <summary>Very common subtitle words for one language. Text is scored by how many of its words appear here.</summary>
internal sealed class LanguageProfile(string code, Script script, string words)
{
    public string Code { get; } = code;
    public Script Script { get; } = script;
    public HashSet<string> Words { get; } = new(
        words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => LanguageProfiles.Normalize(w, script)),
        StringComparer.Ordinal);
}

/// <summary>
/// Stopword lists, native alphabets and the legacy code pages each language is written in.
/// Sibling languages (Danish/Norwegian, Czech/Slovak, Croatian/Serbian/Bosnian, Indonesian/Malay)
/// carry the words that tell them apart.
/// </summary>
internal static class LanguageProfiles
{
    public static readonly LanguageProfile[] All =
    [
        // ---- Latin script ----
        new("en", Script.Latin, "the you and i to a it is that of what in me this we don't i'm it's my your no yes have do know be not are he she was for on with just can get all so here there right"),
        new("fr", Script.Latin, "je tu il elle nous vous ils le la les un une des et est pas de du que qui ne ce ça oui non mais moi toi pour avec dans sur très bien ici où pourquoi merci c'est j'ai n'est qu'il suis sont fait vais rien tout mon ma ton"),
        new("es", Script.Latin, "el la los las un una y es no que de en a por para con se lo me te mi tu yo él ella pero sí qué cómo está estoy eres soy muy bien aquí ahora porque gracias nada todo algo hay vamos señor"),
        new("pt", Script.Latin, "o a os as um uma e é não que de do da em no na para com se me te eu você ele ela mas sim como está estou muito bem aqui agora porque obrigado obrigada nada tudo isso isto vamos senhor também vai"),
        new("it", Script.Latin, "il lo la i gli le un una e è non che di da in a per con si mi ti io tu lui lei ma sì cosa come sono sei molto bene qui qua adesso ora perché grazie niente tutto questo quello andiamo signore ciao"),
        new("de", Script.Latin, "der die das und ist nicht ich du er sie es wir ihr ein eine zu mit was wie ja nein aber auf für mir dich dir mich hier jetzt warum danke bitte gut so noch schon auch nur kann muss bin bist habe hast"),
        new("nl", Script.Latin, "de het een en is niet ik je jij hij zij we wij ze dat die van in op met voor wat hoe ja nee maar me mij hier nu waarom bedankt alsjeblieft goed zo nog al ook alleen kan moet ben bent heb hebt er"),
        new("sv", Script.Latin, "och att det är inte jag du han hon vi ni de en ett som på med för vad hur ja nej men mig dig här nu varför tack bra så också bara kan måste har vill ska var kommer den"),
        new("da", Script.Latin, "og at det er ikke jeg du han hun vi i de en et som på med for hvad hvordan ja nej men mig dig sig her nu hvorfor tak godt så også bare kan skal har vil af have der noget nogen ved"),
        new("no", Script.Latin, "og at det er ikke jeg du han hun vi dere de en et som på med for hva hvordan ja nei men meg deg seg her nå hvorfor takk bra så også bare kan skal har vil av der noe noen vet veldig"),
        new("fi", Script.Latin, "ja on ei se että minä sinä hän me te he mitä miten kyllä mutta minun sinun tässä nyt miksi kiitos hyvä niin myös vain voi pitää olen olet oli tämä tuo missä mikä en et kun jos sen"),
        new("et", Script.Latin, "ja on ei see et ma sa mina sina ta me te nad mis kuidas jah aga mul sul siin nüüd miks aitäh tänan hea nii ka ainult võib pean olen oled oli seda kes kus kui ning"),
        new("pl", Script.Latin, "nie to się jest w na i z że co jak ale tak ja ty mnie cię mi go już czy tylko jestem jesteś wiem tu tutaj teraz dlaczego gdzie dobrze proszę dziękuję coś nic był była będzie może mam masz"),
        new("cs", Script.Latin, "je to a se na že v jsem jsi není ale co tak jak já ty mi mě tě už ano ne proč kde teď tady děkuji prosím něco nic bude být byl jen když protože opravdu dobře musím vím chci"),
        new("sk", Script.Latin, "je to a sa na že v som si nie ale čo tak ako ja ty mi ma ťa už áno prečo kde teraz tu ďakujem prosím niečo nič bude byť bol len keď pretože naozaj dobre musím viem chcem"),
        new("hu", Script.Latin, "a az és hogy nem ez egy is meg de csak van nincs mi ki mit most itt ott igen jó már még kell vagyok vagy nekem neked miért hol köszönöm kérlek valami semmi volt lesz tudom akarok"),
        new("ro", Script.Latin, "și şi nu e este în la de pe cu că ce să mă te eu tu el ea noi voi dar da am ai sunt ești eşti aici acum unde bine mulțumesc mulţumesc ceva nimic fost va poate vreau știu ştiu"),
        new("hr", Script.Latin, "je da ne se i u to sam si smo na za ali kako sve mi ti on ona ovo ono nije bio biti samo sada kad zašto hvala molim dobro što ovdje gdje htio tko lijepo nešto ništa kamo"),
        new("sr", Script.Latin, "je da ne se i u to sam si smo na za ali kako sve mi ti on ona ovo ono nije bio biti samo sada kad zašto hvala molim dobro šta ovde gde hteo ko lepo nešto ništa sa"),
        new("sl", Script.Latin, "je in da ne se to sem si smo na za ampak kako vse kaj tukaj zdaj hvala prosim dobro ni bil ga mi ti on ona lahko zakaj kje tudi samo greš vem"),
        new("tr", Script.Latin, "bir bu ve ne için ben sen o değil var yok çok ama da de mi mı evet hayır şey gibi kadar daha sana beni seni bana nasıl neden burada şimdi tamam lütfen teşekkürler senin benim"),
        new("lt", Script.Latin, "ir ne aš tu tai kas kad bet ar man tau jis ji mes jūs čia dabar kodėl kur gerai ačiū prašau nėra buvo taip yra labai su"),
        new("lv", Script.Latin, "un ir ne es tu tas kas ka bet vai man tev viņš viņa mēs jūs šeit tagad kāpēc kur labi paldies lūdzu nav bija jā ļoti ar"),
        new("id", Script.Latin, "yang dan tidak ini itu aku kau kamu saya dia kita kami mereka apa bagaimana ya tapi ada di ke dari untuk dengan akan sudah bisa saja karena mau terima kasih sekarang kenapa mengapa baik juga hanya harus tahu"),
        new("ms", Script.Latin, "yang dan tak tidak ini itu aku kau awak saya dia kita kami mereka apa bagaimana ya tapi ada di ke dari untuk dengan akan sudah boleh sahaja kerana mahu nak terima kasih sekarang kenapa baik juga hanya mesti tahu tiada"),
        new("vi", Script.Latin, "không là của và có tôi anh em này được một những cho với người đi gì bạn đó ở đây rồi như thế nào sao vậy chúng ta nó cô ông bà cảm ơn phải muốn biết"),

        // ---- Hebrew ----
        new("he", Script.Hebrew, "אני לא את זה מה של על הוא היא אתה כן אבל יש אין רק עם כל אם כי גם שלי לי לך אותו אותך טוב עכשיו פה כאן איפה למה תודה בבקשה אנחנו הם היה הייתי יכול רוצה צריך יודע בסדר מי הזה זאת אתם"),

        // ---- Cyrillic ----
        new("ru", Script.Cyrillic, "не я ты что это в и на он она мы вы они да нет как так но мне тебя меня тебе все всё здесь сейчас почему где спасибо пожалуйста хорошо был была будет может знаю хочу надо его её ну вот если чтобы только"),
        new("uk", Script.Cyrillic, "не я ти що це в у і й на він вона ми ви вони так ні як але мені тебе мене тобі все тут зараз чому де дякую будь ласка добре був була буде може знаю хочу треба його її ну якщо щоб тільки"),
        new("bg", Script.Cyrillic, "не аз ти какво това в и на той тя ние вие те да как така но ми теб мен всичко тук сега защо къде благодаря моля добре беше ще може знам искам трябва го е си съм са"),
        new("sr", Script.Cyrillic, "не ја ти шта то у и на он она ми ви они да како али мени тебе мене све овде сада зашто где хвала молим добро био била ће може знам хоћу треба га је си сам смо су"),
        new("mk", Script.Cyrillic, "не јас ти што ова во и на тој таа ние вие тие да како но мене тебе сè тука сега зошто каде благодарам молам добро беше ќе може знам сакам треба го е си сум сме се"),
        new("be", Script.Cyrillic, "не я ты што гэта у і на ён яна мы вы яны так як але мне цябе мяне усё тут зараз чаму дзе дзякуй калі ласка добра быў была будзе можа ведаю хачу трэба"),

        // ---- Arabic script ----
        new("ar", Script.Arabic, "لا أنا أنت هذا هذه ما ماذا في على من إلى هو هي نحن هم نعم كيف لكن لي لك كل هنا الآن لماذا أين شكرا حسنا كان سوف يمكن أعرف أريد يجب هل مع عن لم لن قد"),
        new("fa", Script.Arabic, "نه من تو این آن چه در به از او ما شما آنها بله چطور اما برای همه اینجا حالا چرا کجا ممنون لطفا خوب بود می است نیست هست را که با خیلی هم"),
        new("ur", Script.Arabic, "نہیں میں تم آپ یہ وہ کیا ہے ہیں تھا کو سے پر کے کی کا اور لیکن ہاں نہ یہاں اب کیوں کہاں شکریہ اچھا ہم مجھے تمہیں ہو"),

        // ---- Greek ----
        new("el", Script.Greek, "να το δεν και τι θα είναι μου σου με από για στο στη τον την που αυτό εγώ εσύ εδώ τώρα πού γιατί ευχαριστώ ναι όχι καλά πολύ"),
    ];

    /// <summary>Lower-case, unify apostrophes; for Arabic script also unify the Arabic/Persian letter variants.</summary>
    public static string Normalize(string word, Script script)
    {
        var w = word.ToLowerInvariant().Replace('\u2019', '\'');
        if (script == Script.Arabic)
        {
            var chars = w.Where(c => c < '\u064B' || c > '\u0652').Select(c => c switch
            {
                '\u064A' or '\u0649' => '\u06CC', // ي ى -> ی
                '\u0643' => '\u06A9',             // ك -> ک
                _ => c,
            });
            w = new string(chars.ToArray());
        }
        return w;
    }

    /// <summary>Single-byte Windows code pages and the languages normally written in them, most likely first.</summary>
    public static readonly (int CodePage, string Name, string[] Languages)[] SingleByteCodePages =
    [
        (1255, "windows-1255", ["he"]),
        (1256, "windows-1256", ["ar", "fa", "ur"]),
        (1251, "windows-1251", ["ru", "uk", "bg", "sr", "mk", "be"]),
        (1253, "windows-1253", ["el"]),
        (874, "windows-874", ["th"]),
        (1252, "windows-1252", ["en", "fr", "es", "pt", "it", "de", "nl", "sv", "da", "no", "fi", "et", "id", "ms"]),
        (1250, "windows-1250", ["pl", "cs", "sk", "hu", "ro", "hr", "sr", "bs", "sl", "de"]),
        (1254, "windows-1254", ["tr"]),
        (1257, "windows-1257", ["lt", "lv", "et"]),
    ];

    /// <summary>Thai is written without spaces, so these are counted as substrings.</summary>
    public static readonly string[] ThaiWords =
        ["ไม่", "ที่", "คุณ", "ฉัน", "เรา", "นี้", "จะ", "ได้", "เป็น", "อะไร", "ขอบคุณ", "ครับ", "ค่ะ", "มี", "ไป", "มา", "ให้", "แล้ว", "นะ", "อยู่"];

    /// <summary>Script each single-byte code page is for: the decoded text must be in it.</summary>
    public static Script ScriptOf(int codePage) => codePage switch
    {
        1255 => Script.Hebrew,
        1256 => Script.Arabic,
        1251 => Script.Cyrillic,
        1253 => Script.Greek,
        874 => Script.Thai,
        _ => Script.Latin,
    };

    /// <summary>Very common Korean syllables: real Korean is full of them, misdecoded bytes are not.</summary>
    public const string CommonHangul =
        "이다는가에요하고지서어아나의을를도해게있거기그수리사시한들대우니무내보로면라자말것안없정일주저좋네야까래잘왜뭐너제여오만좀더원했돼되요죠겠습니까세걸알모르때";

    /// <summary>East Asian multi-byte encodings, tried only when no single-byte code page fits.</summary>
    public static readonly (int CodePage, string Name, string Language)[] MultiByteCodePages =
    [
        (932, "shift_jis", "ja"),
        (936, "gbk", "zh"),
        (950, "big5", "zh"),
        (949, "cp949", "ko"),
    ];

    /// <summary>Letters each Latin-script language uses beyond Latin-1 (lower case).</summary>
    public static readonly Dictionary<string, string> LatinExtras = new()
    {
        ["pl"] = "ąćęłńóśźż",
        ["cs"] = "áčďéěíňóřšťúůýž",
        ["sk"] = "áäčďéíĺľňóôŕšťúýž",
        ["hu"] = "áéíóöőúüű",
        ["ro"] = "ăâîșşțţ",
        ["hr"] = "čćđšž",
        ["sr"] = "čćđšž",
        ["bs"] = "čćđšž",
        ["sl"] = "čćšž",
        ["tr"] = "çğıöşüâîû",
        ["lt"] = "ąčęėįšųūž",
        ["lv"] = "āčēģīķļņšūž",
        ["et"] = "äõöüšž",
        ["vi"] = "ăâđêôơư",
    };

    /// <summary>Pairs that share most of their vocabulary; a file named with one is not "wrong" if the text looks like the other.</summary>
    public static bool AreSiblings(string a, string b)
    {
        string[][] groups = [["hr", "sr", "bs"], ["da", "no"], ["cs", "sk"], ["id", "ms"]];
        return a == b || groups.Any(g => g.Contains(a) && g.Contains(b));
    }

    /// <summary>Very frequent Chinese characters (simplified and traditional). Real Chinese text is full of
    /// them; text decoded with the wrong East Asian encoding is not.</summary>
    public const string CommonChinese =
        "的一是不了人我在有他这這个個们們中来來上大为為和国國地到以说說时時要就出会會可也你对對生能而子那得于於着著下自之年过過发發后後作里裡用道行所然家种種事成方多经經么麼去法学學如都同现現当當没沒动動面起看定天分还還进進好小部其些主样樣理心她本前开開但因只从從想实實日军軍者意无無力它与與长長把机機十民第公此已工使情明性知全三又关關点點正业業外将將两兩高间間由问問很最重并並物手应應战戰向头頭文体體政美相见見被利什二等产產或新己制制身果加西斯月话話合回特代内內信表化老给給世位次度门門任常先海通教儿兒原东東声聲提立及比员員解水名真论論处處走义義各入几幾口认認条條平系气氣题題活尔爾更别別打女变變四神总總何电電数數安少报報才结結反受目太量再感建务務做接必场場件计計管期市直德资資命山金指克许許统統区區保至队隊形社便空决決治展马馬科司五基眼书書非则則听聽白却界达達光放强強即像难難且权權思王象完设設式色路记記南品住告类類求据據程北边邊死张張该該交规規万萬取拉格望觉覺术術领領共确確传傳师師观觀清今切院让讓识識候带帶导導争爭运運笑飞飛风風步改收根干乾谁誰吗嗎呢吧啊哪儿兒喜欢歡谢謝请請对不起們";
}
