StillLynx
=====================

(Le français suit l'anglais.)

StillLynx makes a finish image of a FinishLynx race with a yellow line
at each skater's finish time, labelled with the lane and the time. It reads the
race's results (.lif), has a second FinishLynx open a copy of the event through
remote control, exports each camera's image and draws the lines.

Before the meet
- Start a second FinishLynx (the "render FinishLynx"), not the one used for scoring.
- In it, turn on remote control (TCP) and note the port.
- In StillLynx, open File > Settings and set the results folder, the
  events folder, the output folder and the FinishLynx host and port. Click Test.

Export
- Select a race once it is scored, then click Export Image (Ctrl+E, or Cmd+E on a
  Mac). The images go to the output folder: <race>-cam1.jpg, <race>-cam2.jpg, ...
- Exporting a race again replaces its images.
- Races that GcpvLynx merged (10C and 10D as 10CD) give one image, 10CD-cam1.jpg,
  also after the unmerge. The skater of 10D has a line in another colour and a
  label that starts with 10D.

Windows
- Extract the zip file to a folder, for example Documents\StillLynx.
- Start StillLynx.exe. You do not need to install .NET.
- Windows can show "Windows protected your PC", because the program is not signed.
  Click More info, then Run anyway.

Mac (Apple Silicon)
- Extract the zip file and move StillLynx.app to Applications.
- The app is not notarized by Apple. The first time, macOS refuses to open it:
  open System Settings > Privacy & Security, and click Open Anyway next to
  StillLynx. (On older macOS: right-click the app, then Open.)

Update
- Close the app and replace it with the new one. Your settings are kept.


Français
========

L'Exportateur d'images d'arrivée crée une image d'arrivée d'une course FinishLynx
avec une ligne jaune au temps d'arrivée de chaque patineur, avec le couloir et le
temps. Il lit les résultats de la course (.lif), fait ouvrir une copie de
l'épreuve par un deuxième FinishLynx en contrôle à distance, exporte l'image de
chaque caméra et trace les lignes.

Avant la compétition
- Démarrez un deuxième FinishLynx (le « FinishLynx de rendu »), pas celui qui sert
  au pointage.
- Dans celui-ci, activez le contrôle à distance (TCP) et notez le port.
- Dans l'Exportateur, ouvrez Fichier > Paramètres et choisissez le dossier des
  résultats, le dossier des épreuves, le dossier de sortie, puis l'hôte et le port
  de FinishLynx. Cliquez sur Tester.
- Pour changer la langue, menu Langue.

Exportation
- Sélectionnez une course une fois pointée, puis cliquez sur Exporter l'image
  (Ctrl+E, ou Cmd+E sur Mac). Les images vont dans le dossier de sortie :
  <course>-cam1.jpg, <course>-cam2.jpg, ...
- Exporter une course de nouveau remplace ses images.
- Les courses fusionnées par GcpvLynx (10C et 10D en 10CD) donnent une seule image,
  10CD-cam1.jpg, même une fois séparées. Le patineur de 10D a une ligne d'une autre
  couleur et une étiquette qui commence par 10D.

Windows
- Extrayez le fichier zip dans un dossier, par exemple Documents\StillLynx.
- Démarrez StillLynx.exe. Vous n'avez pas à installer .NET.
- Windows peut afficher « Windows a protégé votre ordinateur », car le programme
  n'est pas signé. Cliquez sur Informations complémentaires, puis sur Exécuter
  quand même.

Mac (Apple Silicon)
- Extrayez le fichier zip et déplacez StillLynx.app dans Applications.
- L'application n'est pas notarisée par Apple. La première fois, macOS refuse de
  l'ouvrir : ouvrez Réglages Système > Confidentialité et sécurité, puis cliquez sur
  Ouvrir quand même à côté de StillLynx. (Sur un macOS plus ancien :
  clic droit sur l'application, puis Ouvrir.)

Mise à jour
- Fermez l'application et remplacez-la par la nouvelle. Vos paramètres sont
  conservés.
