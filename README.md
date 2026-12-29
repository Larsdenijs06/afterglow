# Afterglow

Je Spotify-muziek als platenkast, met een draaitafel, songteksten en spelletjes. Voor Windows. Heb je een Mac? Gebruik dan [Afterglow voor Mac](https://github.com/Larsdenijs06/afterglow-mac).

## Installeren

1. Download **Afterglow.installeren.exe** bij [Releases](../../releases/latest) en open het.
2. Windows kan waarschuwen dat de maker onbekend is, want het programma is niet ondertekend. Vertrouw je het, klik dan op **Meer informatie** en **Toch uitvoeren**.
3. Klik op **Installeren** en daarna op **Openen**.

Je hoeft geen beheerder te zijn. Verwijderen gaat via de Windows-instellingen, bij Geïnstalleerde apps.

## Koppelen met Spotify

Je hebt **Spotify Premium** nodig en een eigen, gratis koppeling. Dat instellen duurt ongeveer 2 minuten en hoeft maar één keer.

1. Open het [Spotify Developer Dashboard](https://developer.spotify.com/dashboard) en log in met je gewone Spotify-account.
2. Klik op **Create app** en vul een naam en beschrijving in, bijvoorbeeld *Afterglow*.
3. Zet bij **Redirect URIs** precies dit adres en klik op **Add**: `http://127.0.0.1:8888/`
4. Vink **Web API** en **Web Playback SDK** aan, ga akkoord met de voorwaarden en klik op **Save**.
5. Kopieer de **Client ID**, plak hem in Afterglow en klik op **Koppel met Spotify**.

Eerst rondkijken kan ook: klik op **Eerst een demo bekijken**.

Zet voor de beste werking ook de gewone Spotify-app op je pc.

## Zelf bouwen

Draai `bash Afterglow/desktop/bouw.sh` in Git Bash. Je hebt daarvoor ook Python en de Windows 10/11 SDK (10.0.26100) nodig.

Afterglow is een hobbyproject en hoort niet bij Spotify.
