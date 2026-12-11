## 1. Întrebarea

**Întrebarea 9:** Ce model de embeddings găsește cel mai bine fragmentul potrivit din regulament și ajută dacă folosim prefixe?

Am testat pe `regulament.md` (împărțit pe secțiuni, 13 fragmente) cu primele 30 de întrebări din `eval_regulament.json`, puse în `Biblioteca.Agent/eval.json`.

Configurațiile:
- **C1** (referința): embeddinggemma, fără prefixe
- **C2**: embeddinggemma, cu prefixe
- **C3**: nomic-embed-text, cu prefixe

Prefixele sunt texte scurte puse în fața întrebării și a fragmentului, ca modelul să știe care e întrebarea și care e documentul. Fiecare model are prefixele lui: embeddinggemma folosește `task: search result | query:` și `title: none | text:`, iar nomic folosește `search_query:` și `search_document:`.

Măsura este recall@1, recall@3 și recall@5: la câte întrebări din 30 fragmentul corect apare pe primul loc, în primele 3, respectiv în primele 5 rezultate. Le-am calculat cu `Biblioteca.Agent`, opțiunea 4. Fișierele cu rezultate sunt în `Biblioteca.Agent/results/`.

## 2. Rezultatele

|Configurația|Rezultate|
|-|-|
|C1 · embeddinggemma, fără prefixe|recall@1 = 0,833 · recall@3 = 0,9 · recall@5 = 0,933|
|C2 · embeddinggemma, cu prefixe|recall@1 = 0,9 · recall@3 = 0,9 · recall@5 = 0,967|
|C3 · nomic-embed-text, cu prefixe|recall@1 = 0,667 · recall@3 = 0,867 · recall@5 = 0,9|

Ambele modele dau vectori de 768 de numere.

## 3. Concluzia și implementarea

* Configurația aleasă: **C2** · de ce: a ieșit cea mai bună la toate trei măsurile. Față de C1 am schimbat doar prefixele, și fragmentul corect a ieșit primul la 27 de întrebări din 30, față de 25. Deci prefixele ajută. nomic-embed-text a ieșit cel mai slab, chiar și cu prefixe (doar 20 din 30 pe primul loc). Cred că motivul e că a fost antrenat mai ales pe texte în engleză, iar regulamentul și întrebările sunt în română. Am observat și că scorurile lui sunt toate mari și apropiate între ele, așa că deosebește mai greu fragmentul corect de celelalte.
* Unde este implementată în aplicație:
  - `Biblioteca/appsettings.json`, secțiunea `Embeddings`: aici se alege modelul și dacă folosim prefixe. Acum e setat pe C2.
  - `Biblioteca/Rag/DocumentIndex.cs`: pune prefixul de document când indexează și prefixul de întrebare când caută; calculează și dimensiunea vectorilor.
  - Pagina Admin „Index” (`/Admin/RagIndex`, din `AdminController.cs` și `Views/Admin/RagIndex.cshtml`): arată modelul folosit, dimensiunea vectorilor, prefixele și câte fragmente are indexul.

## 4. Folosirea AI

* Instrumente folosite: Claude
* La ce pași: m-a ajutat la codul pentru alegerea modelului și a prefixelor, la pagina „Index” și la forma raportului. Cele trei rulări, cifrele și alegerea configurației le-am făcut eu.
