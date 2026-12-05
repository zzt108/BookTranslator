# BookTranslator – könyvfordítás a saját gépeden

## Mi micsoda (ELI5)

| Darab | Hasonlat | Mit csinál |
|---|---|---|
| **Modell** (`.gguf` fájl) | a film | maga a „fordító agy”, egy kb. 7–30 GB-os fájl |
| **llama.cpp / llama-server** | a VLC lejátszó | betölti a modellt, és csinál belőle egy helyi „ChatGPT”-t a `http://localhost:8080` címen. Internet nem kell hozzá, semmi nem megy ki a gépről |
| **BookTranslator.exe** (ez a program) | a gyakornok | szétszedi a könyvet kb. 800 szavas darabokra, egyenként odaviszi a fordítónak, és a végén összefűzi EPUB-ba |

**Miért darabonként?** Egy hosszú szöveg végére a modell elfelejti az elejét, és ha hajnali 3-kor elszáll valami, nem akarod elölről kezdeni. A program minden darabhoz odaadja a **szójegyzéket** (nevek) és az **előző bekezdés fordítását**, így a hangnem és a nevek nem ugrálnak.

---

## 1. Telepítés (egyszer)

PowerShellben:

```powershell
winget install llama.cpp
```

Utána **nyiss új PowerShell ablakot** (a PATH csak így frissül). .NET 8 SDK is kell: `dotnet --version`. Ha nincs: `winget install Microsoft.DotNet.SDK.8`.

## 2. A modell elindítása (1. ablak – ez végig nyitva marad)

**A) Qwen3.6-35B-A3B** (ezzel kezdd; ez a biztos befutó):

```powershell
llama-server -hf unsloth/Qwen3.6-35B-A3B-GGUF:Q6_K -ngl 99 --n-cpu-moe 40 -c 16384 --jinja
```

Az első indításkor kb. 29 GB-ot tölt le, ez időbe telik. Akkor kész, amikor ezt írja ki: `server is listening on http://127.0.0.1:8080`.
**Próba:** nyisd meg böngészőben a `http://localhost:8080` címet. Van ott egy chat felület; írj neki valamit magyarul.

> **Mi az a `--n-cpu-moe 40`?** A modell egy 40 emeletes ház. Ennyi emelet „nehéz bútorát” (az expert rétegeket) a RAM-ba (pincébe) teszi, mert a 8 GB-os videokártyába nem fér be minden.
> Ha a 40-nel megy, próbáld meg 30-cal, aztán 25-tel: így több marad a gyors GPU-n, és gyorsabb lesz.
> Ha hibával leáll (out of memory), lépj vissza egy fokot. Feladatkezelő → Teljesítmény → GPU → „Dedikált GPU-memória”: ott látod, mennyire van tele.

**B) TranslateGemma 12B** (kifejezetten fordítónak tanították, és teljesen elfér a GPU-n, ezért gyors):

```powershell
llama-server -hf 42ailab/TranslateGemma-12B-GGUF:Q4_K_M -ngl 99 -c 8192
```

> Ezzel a programmal **nem teszteltem**. A TranslateGemma a model card szerint saját prompt formátumot szeret. Ha furcsa a kimenete (kommentál, angolul válaszol), maradj a Qwennél.

Egyszerre csak egy modell fusson (mindkettő a 8080-as portot használja).

## 3. A program lefordítása (egyszer)

A projekt mappájában (2. ablak):

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -o C:\Tools\BookTranslator
```

Ezután a `C:\Tools\BookTranslator\BookTranslator.exe` a program. (Vagy fejlesztés közben: `dotnet run -- <kapcsolók>`.)

## 4. Használat – mindig ebben a sorrendben

**a) Száraz futás:** csak beolvas, nem fordít. Kiírja, hány darab lesz, és a mappába teszi a `forras.md` fájlt. **Nézd meg**, hogy jól olvasta-e be a szöveget (PDF-nél ez különösen fontos).

```powershell
C:\Tools\BookTranslator\BookTranslator.exe "C:\Konyvek\konyv.epub" --dry-run
```

**b) Szójegyzék:** másold le a `glossary.example.txt` fájlt `glossary.txt` néven, és írd bele a főbb neveket és kifejezéseket (`Eredeti = Magyar`, soronként).

**c) Próbafordítás:** csak az első 3 darab, ami pár perc. Olvasd el az eredményt (`konyv.hu.md`).

```powershell
BookTranslator.exe "C:\Konyvek\konyv.epub" --glossary glossary.txt --limit 3
```

Ha két modellt hasonlítanál össze, adj nekik külön mappát: `--out C:\Konyvek\proba_qwen` és `--out C:\Konyvek\proba_gemma`.

**d) Éles futás:** ugyanaz `--limit` nélkül. Elindítod, és mehetsz aludni.

```powershell
BookTranslator.exe "C:\Konyvek\konyv.epub" --glossary glossary.txt
```

A program kiírja, hol tart, milyen gyors (token/s), és nagyjából mennyi van még hátra.

**Megszakítás:** Ctrl+C. Ugyanazzal a paranccsal újraindítva **onnan folytatja**, ahol abbahagyta, mert minden kész darab külön fájlba kerül a `darabok` mappában.
⚠️ Ha menet közben **modellt vagy szójegyzéket cserélsz**, használj új `--out` mappát. Különben a könyv eleje az egyik, a vége a másik beállítással készül.

## 5. Eredmény

A könyv melletti `<konyvnev>_forditas` mappában:
- `konyv.hu.epub`: e-bookként olvasható (Calibre, Kobo, Apple Books, Send to Kindle)
- `konyv.hu.md`: sima szöveg átnézéshez
- `forras.md`: amit a program kinyert az eredetiből
- `darabok\`: a fordított darabok egyenként. Ezeket kézzel is javíthatod: utána futtasd újra ugyanazt a parancsot, és a program fordítás nélkül, a javított darabokból rakja össze újra az EPUB-ot (ehhez a llama-servernek sem kell futnia). Ha egy darabot újra akarsz fordíttatni, töröld a fájlját.

## Gyakori bajok

| Tünet | Ok / megoldás |
|---|---|
| „Nem érem el a modellt” | Nem fut a llama-server az 1. ablakban, vagy még tölt |
| Éjjel megállt | **Windows alvó mód!** Fordítás idejére: Beállítások → Energiaellátás → Alvás: Soha. Legyen töltőn, PredatorSense-ben Performance mód |
| Out of memory a llama-servernél | Növeld a `--n-cpu-moe` értékét, vagy csökkentsd a `-c` értékét |
| PDF-nél üres a `forras.md` | Szkennelt PDF (kép, nem szöveg). Ehhez OCR kell, ez a program nem tud OCR-t |
| PDF-nél fejléc vagy élőfej ismétlődik a szövegben | A PDF-nek ilyen a természete. Ha van EPUB-od, inkább azt használd |
| Fura, szó szerinti mondatok | Ez a modell korlátja. Próbáld a másik modellt, vagy a Qwen nagyobb kvantálását (Q8_0) |

## Az összes kapcsoló

```
--dry-run            csak beolvas, nem fordít
--limit N            csak az első N darab
--glossary FILE      szójegyzék
--out MAPPA          kimeneti mappa
--words N            darabméret szavakban (alap: 800)
--from / --to        nyelvek angolul (alap: English → Hungarian)
--endpoint URL       alap: http://localhost:8080
--temperature X      alap: 0.3 (lejjebb: szolgaibb, feljebb: szabadabb)
--pdf-pages N        PDF-nél ennyi oldal = egy fejezet (alap: 15)
```
