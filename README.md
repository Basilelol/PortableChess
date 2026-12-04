# ♞ Portable Chess

Una piccola scacchiera per Windows che resta in primo piano mentre lavori. Gioca contro te stesso o contro Stockfish scegliendo il suo ELO, e rivedi le tue partite da file PGN.

**[⬇ Scarica l'installer per Windows](https://github.com/Basilelol/PortableChess/releases/latest/download/PortableChess-Setup.exe)** · [Versione portable (.zip)](https://github.com/Basilelol/PortableChess/releases/latest/download/PortableChess-Portable.zip) · [Tutte le versioni](https://github.com/Basilelol/PortableChess/releases)

---

## Installazione

### Con l'installer (consigliato)

1. Scarica **`PortableChess-Setup.exe`** dall'ultima [release](https://github.com/Basilelol/PortableChess/releases/latest).
2. Avvialo e segui la procedura guidata. Per impostazione predefinita installa solo per il tuo utente e non chiede permessi di amministratore; puoi scegliere "tutti gli utenti" nella prima schermata.
3. Al termine trovi Portable Chess nel menu Start (e sul desktop, se hai spuntato l'opzione).

> **Avviso di Windows SmartScreen.** L'eseguibile non è ancora firmato digitalmente, quindi al primo avvio Windows può mostrare "Windows ha protetto il PC". Clicca **Ulteriori informazioni → Esegui comunque**.

Per disinstallare: *Impostazioni → App → App installate → Portable Chess → Disinstalla*. Le partite salvate restano in `%LocalAppData%\PortableChess`; cancella quella cartella se vuoi rimuovere anche lo storico.

### Versione portable (senza installazione)

1. Scarica **`PortableChess-Portable.zip`** e estrailo dove vuoi (anche su una chiavetta USB).
2. Avvia `PortableChess.exe`. Tieni insieme tutti i file della cartella, compresa la sottocartella `stockfish`.

Entrambe le versioni includono già il runtime .NET e il motore Stockfish: non serve installare altro.

**Requisiti:** Windows 10 o 11 a 64 bit.

## Come si usa

| Cosa vuoi fare | Come |
| --- | --- |
| Iniziare una partita | Scegli la modalità (**Gioco libero** o contro **Stockfish**) e premi **Inizia partita** |
| Muovere un pezzo | Clicca il pezzo e poi la casa di arrivo, oppure trascinalo |
| Regolare la forza di Stockfish | Usa il cursore ELO (da 1320 a 3190) e scegli il tuo colore |
| Annotare la scacchiera | Clic destro su una casa per evidenziarla, trascina col destro per disegnare una freccia; un clic sinistro cancella tutto |
| Modalità compatta | Premi **Compatta**: resta solo la scacchiera con gli orologi, sempre in primo piano. **Esc** riporta all'interfaccia completa |
| Annullare / ricominciare | **Annulla mossa** e **Nuova partita** |
| Salvare | Le partite finite si salvano da sole; **Salva** registra quella in corso |
| Rivedere una partita | **Apri PGN** importa un file, **Storico** riapre le partite salvate; scorri le mosse con i pulsanti avanti/indietro |
| Tema | **Tema scuro** alterna chiaro e scuro |

Dettagli utili:

- Gli orologi partono da 10 minuti per lato; la promozione è sempre a donna.
- La barra di valutazione verticale mostra il giudizio di Stockfish dal punto di vista del Bianco.
- L'ELO di Stockfish è un obiettivo approssimato (`UCI_LimitStrength`, `UCI_Elo`, `Skill Level`), non un rating garantito.
- Dati salvati in `%LocalAppData%\PortableChess`: `games.json` (storico), `startup.log` (errori), `review-prompt.json` (quando chiedere una recensione).
- L'app non fa richieste di rete. L'unico collegamento esterno è la pagina delle recensioni, che si apre nel browser solo se scegli **Lascia una recensione**.

## Compilare dal codice sorgente

Serve il [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Basilelol/PortableChess.git
cd PortableChess
dotnet run
```

Build portable self-contained (non richiede .NET sul PC di destinazione):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:SiteUrl=https://tuo-dominio
```

L'output è in `bin/Release/net10.0-windows/win-x64/publish/`. `SiteUrl` è l'indirizzo del sito usato dalla richiesta di recensione; se lo ometti, l'app apre questa pagina GitHub.

Installer (richiede [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```powershell
iscc installer\PortableChess.iss /DAppVersion=1.0.0
```

Il file finisce in `dist/PortableChess-Setup.exe`.

## Pubblicare una nuova versione

Il workflow [`.github/workflows/release.yml`](.github/workflows/release.yml) compila tutto su GitHub Actions. Basta creare un tag:

```powershell
git tag v1.0.0
git push origin v1.0.0
```

Il workflow crea la release con `PortableChess-Setup.exe` e `PortableChess-Portable.zip`. I nomi dei file restano sempre uguali, così il link "latest" del sito punta sempre all'ultima versione. Imposta la variabile di repository `SITE_URL` (*Settings → Secrets and variables → Actions → Variables*) con l'indirizzo del sito.

## Crediti e licenze

Portable Chess include [Stockfish](https://stockfishchess.org/), distribuito sotto licenza GNU GPL v3: il testo è in [`stockfish/Copying.txt`](stockfish/Copying.txt) e il codice sorgente in [`stockfish/src`](stockfish/src). L'app comunica con il motore localmente tramite il protocollo UCI.
