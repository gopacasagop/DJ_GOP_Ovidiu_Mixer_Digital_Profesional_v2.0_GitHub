# DJ GOP Ovidiu Mixer Digital Profesional v2.0

**Creat și dezvoltat de GOP Ovidiu — Decembrie 2026**  
Aplicație nativă Windows (C# .NET 8, Windows Core Audio / WASAPI).

## Noutăți în v2.0
- **Motor grafic ultra-rapid (60 FPS, zero lag):** toate pensulele, creioanele și fonturile sunt cache-uite (0 alocări GDI+ pe cadru), iar citirea VU-metrelor, ducking-ului și aplicațiilor active rulează pe un fir de execuție separat în fundal.
- **VU-metre realiste după muzică:** scalare perceptivă logaritmică, atac instant și revenire naturală, cu pragurile clasice **60% verde, 20% galben, 10% portocaliu, 10% roșu** + Peak Hold.
- **Chenar luminos reactiv + 20 de culori:** chenarul fiecărui canal pulsează în funcție de volumul muzicii, cu 20 de teme de culoare selectabile din bara de sus.
- **Slidere orizontale de Balance (Stânga / Dreapta)** pe fiecare ieșire.
- **Numărare corectă plăci reale vs. GPU/HDMI:** afișează `3/10 plăci reale` (excluzând NVIDIA/AMD/Intel HDMI din limita de 10), dar afișează **toate** ieșirile audio, inclusiv HDMI.
- **Afișare directă a aplicației active** (ex. `Winamp`, `Chrome`) pe fiecare placă de ieșire, plus redenumire manuală (dublu-click pe nume) și nume complet vizibil.
- **Fereastră complet redimensionabilă fără bară de scroll verticală:** poți mări sau micșora fereastra din orice margine, iar toate butoanele (`EQ`, `DUCK`, `Balance`, `MUTE`, `Aplicații`, `Rutează`) rămân 100% vizibile.
- **Zero avertismente la compilare (CS8602 rezolvat).**
