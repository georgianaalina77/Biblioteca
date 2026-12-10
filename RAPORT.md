## 1. Întrebarea

**9.** Ce model de embeddings, cu sau fără prefixe, găsește cel mai bine fragmentul corect din regulament? · Măsura: **recall@k**

- Datele: `regulament.md` (13 secțiuni, chunking „sectiuni”) + primele 30 de întrebări din `eval_regulament.json` (în `Biblioteca.Agent/eval.json`).
- Configurațiile (restul e identic: aceleași fragmente, aceleași întrebări, top 5):
  - **C1** (referința): `embeddinggemma`, fără prefixe
  - **C2**: `embeddinggemma`, cu prefixe (`task: search result | query: ` / `title: none | text: `)
  - **C3**: `nomic-embed-text`, cu prefixe (`search_query: ` / `search_document: `)
- Măsura: recall@1, recall@3, recall@5 = proporția întrebărilor la care fragmentul așteptat apare în primele 1 / 3 / 5 rezultate. Calculată automat de `Biblioteca.Agent`, opțiunea 4. Fișierele complete: `Biblioteca.Agent/results/`.

## 2. Rezultatele

|Configurația|Rezultate|
|-|-|
|C1 · embeddinggemma, fără prefixe|recall@1 = 0,833 · recall@3 = 0,9 · recall@5 = 0,933|
|C2 · embeddinggemma, cu prefixe|recall@1 = 0,9 · recall@3 = 0,9 · recall@5 = 0,967|
|C3 · nomic-embed-text, cu prefixe|recall@1 = 0,667 · recall@3 = 0,867 · recall@5 = 0,9|

Dimensiunea vectorilor: 768 la ambele modele.

## 3. Concluzia și implementarea

* Configurația aleasă: **C2** (embeddinggemma, cu prefixe) · de ce: are cel mai bun recall la toate cele trei măsuri. Față de C1, singura diferență sunt prefixele, iar recall@1 crește de la 0,833 la 0,9 (fragmentul corect e primul la 27 din 30 de întrebări, față de 25), deci prefixele ajută modelul să distingă întrebarea de document. Modelul contează mai mult decât prefixele: nomic-embed-text, chiar cu prefixe, are cel mai slab recall@1 (0,667); este antrenat în principal pe engleză, iar regulamentul și întrebările sunt în română. Scorurile lui sunt mari și apropiate între ele (0,63–0,78), deci separă mai greu fragmentul corect de celelalte.
* Unde este implementată în aplicație:
  - `Biblioteca/appsettings.json`, secțiunea `Embeddings` (`Model` = embeddinggemma, `Prefixes` = true): configurația câștigătoare, citită la pornire în `Program.cs`.
  - `Biblioteca/Rag/DocumentIndex.cs`: adaugă prefixul de document la indexare și prefixul de întrebare la căutare; măsoară dimensiunea vectorilor.
  - Pagina Admin „Index” (`/Admin/RagIndex`): `Controllers/AdminController.cs` + `Views/Admin/RagIndex.cshtml`, afișează modelul de embeddings, dimensiunea vectorilor, prefixele, strategia de chunking și numărul de fragmente.

## 4. Folosirea AI

* Instrumente folosite: Claude (Anthropic)
* La ce pași: scrierea codului pentru configurarea modelului și a prefixelor, pagina Admin „Index” și structura raportului. Rularea celor trei evaluări și alegerea configurației au fost făcute de mine.
