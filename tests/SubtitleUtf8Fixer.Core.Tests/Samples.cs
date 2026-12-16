namespace SubtitleUtf8Fixer.Core.Tests;

/// <summary>A few everyday subtitle lines per language (written for these tests).</summary>
internal static class Samples
{
    public static readonly Dictionary<string, string[]> Lines = new()
    {
        ["en"] = ["I don't know what you mean.", "That's very good, thank you so much.", "Where are you going now?", "We have to get out of here right now.", "She is not here, I'm sorry.", "What is wrong with you?", "Let's meet at the café."],
        ["fr"] = ["Je ne sais pas ce que tu veux dire.", "C'est très bien, merci beaucoup.", "Où est-ce que vous allez maintenant ?", "Il faut qu'on parte d'ici tout de suite.", "Elle n'est pas là, je suis désolé.", "Qu'est-ce qui se passe avec toi ?"],
        ["es"] = ["No sé lo que quieres decir.", "Está muy bien, muchas gracias.", "¿Adónde vas ahora?", "Tenemos que salir de aquí ahora mismo.", "Ella no está aquí, lo siento.", "¿Qué te pasa a ti?"],
        ["pt"] = ["Eu não sei o que você quer dizer.", "Está muito bem, obrigado.", "Para onde você vai agora?", "Temos que sair daqui agora mesmo.", "Ela não está aqui, sinto muito.", "O que está acontecendo com você?"],
        ["it"] = ["Non so cosa vuoi dire.", "Va molto bene, grazie mille.", "Dove vai adesso?", "Dobbiamo andarcene da qui subito.", "Lei non è qui, mi dispiace.", "Che cosa ti succede?"],
        ["de"] = ["Ich weiß nicht, was du meinst.", "Das ist sehr gut, vielen Dank.", "Wohin gehst du jetzt?", "Wir müssen sofort hier raus.", "Sie ist nicht hier, es tut mir leid.", "Was ist los mit dir?"],
        ["nl"] = ["Ik weet niet wat je bedoelt.", "Dat is heel goed, dank je wel.", "Waar ga je nu naartoe?", "We moeten hier meteen weg.", "Ze is er niet, het spijt me.", "Wat is er met jou aan de hand?", "Zullen we naar het café gaan?"],
        ["sv"] = ["Jag vet inte vad du menar.", "Det är mycket bra, tack så mycket.", "Vart ska du gå nu?", "Vi måste härifrån med en gång.", "Hon är inte här, jag är ledsen.", "Vad är det med dig?"],
        ["da"] = ["Jeg ved ikke, hvad du mener.", "Det er meget godt, mange tak.", "Hvor skal du hen nu?", "Vi skal væk herfra med det samme.", "Hun er her ikke, jeg er ked af det.", "Hvad er der galt med dig?"],
        ["no"] = ["Jeg vet ikke hva du mener.", "Det er veldig bra, tusen takk.", "Hvor skal du nå?", "Vi må komme oss vekk herfra med en gang.", "Hun er ikke her, jeg beklager.", "Hva er det med deg?"],
        ["fi"] = ["En tiedä, mitä tarkoitat.", "Se on todella hyvä, kiitos paljon.", "Minne sinä menet nyt?", "Meidän täytyy lähteä täältä heti.", "Hän ei ole täällä, olen pahoillani.", "Mikä sinua vaivaa?"],
        ["et"] = ["Ma ei tea, mida sa mõtled.", "See on väga hea, suur aitäh.", "Kuhu sa nüüd lähed?", "Me peame siit kohe minema.", "Ta ei ole siin, mul on kahju.", "Mis sinuga lahti on?"],
        ["pl"] = ["Nie wiem, co masz na myśli.", "To jest bardzo dobre, dziękuję bardzo.", "Dokąd teraz idziesz?", "Musimy się stąd natychmiast wynosić.", "Jej tu nie ma, przykro mi.", "Co się z tobą dzieje?"],
        ["cs"] = ["Nevím, co tím myslíš.", "To je velmi dobré, děkuji moc.", "Kam teď jdeš?", "Musíme odsud hned zmizet.", "Není tady, je mi líto.", "Co se s tebou děje?"],
        ["sk"] = ["Neviem, čo tým myslíš.", "To je veľmi dobré, ďakujem pekne.", "Kam teraz ideš?", "Musíme odtiaľto hneď zmiznúť.", "Nie je tu, je mi ľúto.", "Čo sa s tebou deje?"],
        ["hu"] = ["Nem tudom, mire gondolsz.", "Ez nagyon jó, köszönöm szépen.", "Hová mész most?", "Azonnal el kell tűnnünk innen.", "Nincs itt, sajnálom.", "Mi van veled?"],
        ["ro"] = ["Nu ştiu ce vrei să spui.", "Este foarte bine, mulţumesc mult.", "Unde te duci acum?", "Trebuie să plecăm de aici imediat.", "Ea nu este aici, îmi pare rău.", "Ce se întâmplă cu tine?"],
        ["hr"] = ["Ne znam što želiš reći.", "To je jako dobro, hvala lijepa.", "Kamo sada ideš?", "Moramo odmah otići odavde.", "Nije ovdje, žao mi je.", "Što se događa s tobom?"],
        ["sr"] = ["Ne znam šta hoćeš da kažeš.", "To je baš dobro, hvala lepo.", "Gde sada ideš?", "Moramo odmah da odemo odavde.", "Nije ovde, žao mi je.", "Šta se dešava sa tobom?"],
        ["sl"] = ["Ne vem, kaj misliš.", "To je zelo dobro, najlepša hvala.", "Kam greš zdaj?", "Takoj moramo oditi od tu.", "Ni je tukaj, žal mi je.", "Kaj je narobe s tabo?"],
        ["tr"] = ["Ne demek istediğini bilmiyorum.", "Bu çok iyi, çok teşekkür ederim.", "Şimdi nereye gidiyorsun?", "Hemen buradan gitmemiz lazım.", "O burada değil, üzgünüm.", "Senin neyin var?"],
        ["lt"] = ["Aš nežinau, ką tu turi omenyje.", "Tai labai gerai, labai ačiū.", "Kur tu dabar eini?", "Mums reikia iš čia tuoj pat dingti.", "Jos čia nėra, man labai gaila.", "Kas su tavimi darosi?"],
        ["lv"] = ["Es nezinu, ko tu domā.", "Tas ir ļoti labi, liels paldies.", "Kurp tu tagad ej?", "Mums ir jātiek prom no šejienes tūlīt.", "Viņas šeit nav, man žēl.", "Kas ar tevi notiek?"],
        ["id"] = ["Aku tidak tahu apa maksudmu.", "Itu sangat bagus, terima kasih banyak.", "Kamu mau pergi ke mana sekarang?", "Kita harus pergi dari sini sekarang juga.", "Dia tidak ada di sini, maaf.", "Ada apa denganmu?"],
        ["ms"] = ["Saya tak tahu apa maksud awak.", "Itu sangat bagus, terima kasih banyak.", "Awak nak pergi ke mana sekarang?", "Kita mesti pergi dari sini sekarang juga.", "Dia tiada di sini, maaf.", "Kenapa dengan awak?"],
        ["vi"] = ["Tôi không biết bạn muốn nói gì.", "Cái đó rất tốt, cảm ơn bạn nhiều.", "Bây giờ bạn đi đâu?", "Chúng ta phải rời khỏi đây ngay.", "Cô ấy không có ở đây, tôi xin lỗi.", "Bạn bị sao vậy?"],
        ["he"] = ["אני לא יודע למה אתה מתכוון.", "זה טוב מאוד, תודה רבה.", "לאן אתה הולך עכשיו?", "אנחנו חייבים לצאת מכאן מיד.", "היא לא כאן, אני מצטער.", "מה קורה איתך?"],
        ["ar"] = ["لا أعرف ماذا تقصد.", "هذا جيد جدا، شكرا جزيلا.", "إلى أين تذهب الآن؟", "يجب أن نغادر من هنا فورا.", "إنها ليست هنا، أنا آسف.", "ما الذي يحدث معك؟"],
        ["fa"] = ["نمی\u200Cدانم منظورت چیست.", "خیلی خوب است، خیلی ممنون.", "حالا کجا می\u200Cروی؟", "باید فوراً از اینجا برویم.", "او اینجا نیست، متأسفم.", "پدرم گفت که اینجا بمانیم."],
        ["ur"] = ["مجھے نہیں پتا کہ آپ کیا کہہ رہے ہیں۔", "یہ بہت اچھا ہے، آپ کا شکریہ۔", "اب تم کہاں جا رہے ہو؟", "ہمیں ابھی یہاں سے نکلنا ہے۔", "وہ یہاں نہیں ہے، معاف کیجیے۔", "تمہیں کیا ہوا ہے؟"],
        ["ru"] = ["Я не знаю, что ты имеешь в виду.", "Это очень хорошо, спасибо большое.", "Куда ты сейчас идёшь?", "Нам надо уходить отсюда прямо сейчас.", "Её здесь нет, мне очень жаль.", "Что с тобой происходит?"],
        ["uk"] = ["Я не знаю, що ти маєш на увазі.", "Це дуже добре, щиро дякую.", "Куди ти зараз ідеш?", "Нам треба негайно звідси піти.", "Її тут немає, мені шкода.", "Що з тобою відбувається?"],
        ["bg"] = ["Не знам какво искаш да кажеш.", "Това е много добре, благодаря ти.", "Къде отиваш сега?", "Трябва веднага да се махнем оттук.", "Тя не е тук, съжалявам.", "Какво става с теб?"],
        ["sr-Cyrl"] = ["Не знам шта хоћеш да кажеш.", "То је баш добро, хвала лепо.", "Где сада идеш?", "Морамо одмах да одемо одавде.", "Није овде, жао ми је.", "Шта се дешава са тобом?"],
        ["mk"] = ["Не знам што сакаш да кажеш.", "Тоа е многу добро, благодарам.", "Каде одиш сега?", "Мораме веднаш да заминеме од тука.", "Таа не е тука, жал ми е.", "Што се случува со тебе?"],
        ["el"] = ["Δεν ξέρω τι εννοείς.", "Είναι πολύ καλό, ευχαριστώ πολύ.", "Πού πας τώρα;", "Πρέπει να φύγουμε από εδώ αμέσως.", "Δεν είναι εδώ, λυπάμαι.", "Τι συμβαίνει με σένα;"],
        ["th"] = ["ฉันไม่รู้ว่าคุณหมายถึงอะไร", "ดีมาก ขอบคุณมาก", "ตอนนี้คุณจะไปไหน", "เราต้องออกไปจากที่นี่เดี๋ยวนี้", "เธอไม่อยู่ที่นี่ ขอโทษนะ", "เกิดอะไรขึ้นกับคุณ"],
        ["hi"] = ["मुझे नहीं पता कि तुम्हारा क्या मतलब है।", "यह बहुत अच्छा है, बहुत धन्यवाद।", "अब तुम कहाँ जा रहे हो?", "हमें तुरंत यहाँ से निकलना होगा।", "वह यहाँ नहीं है, मुझे माफ़ करना।", "तुम्हें क्या हुआ है?"],
        ["zh-Hans"] = ["我不知道你是什么意思。", "这很好，非常感谢。", "你现在要去哪里？", "我们必须马上离开这里。", "她不在这里，对不起。", "你怎么了？"],
        ["zh-Hant"] = ["我不知道你是什麼意思。", "這很好，非常感謝。", "你現在要去哪裡？", "我們必須馬上離開這裡。", "她不在這裡，對不起。", "你怎麼了？"],
        ["ja"] = ["何を言っているのか分かりません。", "とても良いです、ありがとうございます。", "今どこに行くの？", "すぐにここから出なければならない。", "彼女はここにいません、ごめんなさい。", "どうしたの？"],
        ["ko"] = ["무슨 말인지 모르겠어요.", "아주 좋아요, 정말 고마워요.", "지금 어디 가요?", "우리는 당장 여기서 나가야 해요.", "그녀는 여기 없어요, 미안해요.", "무슨 일이에요?"],
    };

    /// <summary>The ISO code a sample should be detected as.</summary>
    public static string CodeOf(string sample) => sample switch
    {
        "sr-Cyrl" => "sr",
        "zh-Hans" or "zh-Hant" => "zh",
        _ => sample,
    };
}
