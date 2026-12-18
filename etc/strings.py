#!/usr/bin/env python3
"""Writes FinishImageExporter.App/Localization/Strings.resx and Strings.fr.resx from the table below.
Edit the table, then run: python3 etc/strings.py
French follows Quebec typography: a no-break space (U+00A0) before ":" and inside « », no space before "?", "!" or ";"."""
import os
from xml.sax.saxutils import escape

NB = "\u00a0"
S = [
    ("AppTitle", "Finish Image Exporter", "Exportateur d'images d'arrivée"),
    ("MenuFile", "_File", "_Fichier"),
    ("MenuExport", "_Export Image", "_Exporter l'image"),
    ("MenuRefresh", "_Refresh", "_Actualiser"),
    ("MenuSettings", "_Settings…", "_Paramètres…"),
    ("MenuExit", "E_xit", "_Quitter"),
    ("MenuLanguage", "_Language", "_Langue"),
    ("LanguageEnglish", "English", "English"),
    ("LanguageFrench", "Français", "Français"),
    ("MenuHelp", "_Help", "_Aide"),
    ("MenuAbout", "_About", "À _propos"),
    ("ExportButton", "Export Image", "Exporter l'image"),
    ("RacesHeader", "Races", "Courses"),
    ("RacesEmpty", "No result files (.lif) in the results folder.", "Aucun fichier de résultats (.lif) dans le dossier des résultats."),
    ("ColRace", "Race", "Course"),
    ("ColEvent", "Event", "Épreuve"),
    ("ColFinishers", "Finishers", "Arrivées"),
    ("ColChanged", "Changed", "Modifié"),
    ("ColEventFile", "Event file", "Fichier d'épreuve"),
    ("ColLastExport", "Last export", "Dernière exportation"),
    ("EventFileFound", "Found", "Trouvé"),
    ("EventFileNotFound", "Not found", "Introuvable"),
    ("EventFileSeveral", "More than one", "Plus d'un"),
    ("ResultsHeader", "Race", "Course"),
    ("TabResults", "Results", "Résultats"),
    ("TabImages", "Images", "Images"),
    ("ImagesNone", "No images yet. Export this race to see them here.", "Pas encore d'images. Exportez cette course pour les voir ici."),
    ("ImageUnreadable", "The image could not be read. It may still be being written.", "L'image n'a pas pu être lue. Elle est peut-être encore en cours d'écriture."),
    ("ZoomFit", "Fit", "Ajuster"),
    ("ZoomHeight", "Fit height", "Ajuster à la hauteur"),
    ("ZoomActual", "Actual size", "Taille réelle"),
    ("ImageOpen", "Open", "Ouvrir"),
    ("ImageOpenHelp", "Opens the image in the usual image app. Double-clicking the image does the same.", "Ouvre l'image dans l'application d'images habituelle. Un double-clic sur l'image fait de même."),
    ("ResultsNone", "Select a race to see its results.", "Sélectionnez une course pour voir ses résultats."),
    ("ColPlace", "Place", "Rang"),
    ("ColLane", "Lane", "Couloir"),
    ("ColId", "ID", "ID"),
    ("ColName", "Name", "Nom"),
    ("ColTime", "Time", "Temps"),
    ("WarningOpenSettings", "Settings…", "Paramètres…"),
    ("ResultsFolderNotSet", "The results folder is not set.", "Le dossier des résultats n'est pas défini."),
    ("ResultsFolderMissing", "The results folder {0} does not exist.", "Le dossier des résultats {0} n'existe pas."),
    ("EventsFolderNotSet", "The events folder is not set.", "Le dossier des épreuves n'est pas défini."),
    ("EventsFolderMissing", "The events folder {0} does not exist.", "Le dossier des épreuves {0} n'existe pas."),
    ("OutputFolderNotSet", "The output folder is not set.", "Le dossier de sortie n'est pas défini."),
    ("OutputFolderMissing", "The output folder {0} does not exist.", "Le dossier de sortie {0} n'existe pas."),
    ("ProgressCopying", "Copying {0}…", "Copie de {0}…"),
    ("ProgressConnecting", "Connecting to FinishLynx…", "Connexion à FinishLynx…"),
    ("ProgressOpening", "Opening the event in FinishLynx…", "Ouverture de l'épreuve dans FinishLynx…"),
    ("ProgressFindingCameras", "Finding the cameras…", "Recherche des caméras…"),
    ("ProgressCamera", "Camera {0} of {1}…", "Caméra {0} sur {1}…"),
    ("ProgressCleaningUp", "Cleaning up…", "Nettoyage…"),
    ("ExportDone", "Race {0} exported to {1}.", "Course {0} exportée dans {1}."),
    ("ExportOpenFolder", "Open Folder", "Ouvrir le dossier"),
    ("NoteNotInImage", "Camera {0} does not show {1}.", "La caméra {0} ne montre pas {1}."),
    ("NoteApproximate", "On camera {0}, the line of {1} is approximate (capture gap, dashed line).", "Sur la caméra {0}, la ligne de {1} est approximative (trou de capture, ligne pointillée)."),
    ("NoteNoFinishers", "The race has no times, so the images have no lines.", "La course n'a aucun temps, donc les images n'ont aucune ligne."),
    ("ErrorTemporaryFolder", "Could not make the temporary folder.", "Impossible de créer le dossier temporaire."),
    ("ErrorCopy", "Could not copy the race files.", "Impossible de copier les fichiers de la course."),
    ("ErrorReadResults", "Could not read the copied results.", "Impossible de lire les résultats copiés."),
    ("ErrorConnect", "Could not connect to FinishLynx at {0}.", "Impossible de se connecter à FinishLynx à {0}."),
    ("ErrorOpenEvent", "FinishLynx did not open the event.", "FinishLynx n'a pas ouvert l'épreuve."),
    ("ErrorNoImage", "The event has no image.", "L'épreuve n'a aucune image."),
    ("ErrorCamera", "FinishLynx did not answer for camera {0}.", "FinishLynx n'a pas répondu pour la caméra {0}."),
    ("ErrorExportImage", "FinishLynx did not export camera {0}.", "FinishLynx n'a pas exporté la caméra {0}."),
    ("ErrorWriteImage", "Could not write the image of camera {0}.", "Impossible d'écrire l'image de la caméra {0}."),
    ("ErrorUnexpected", "The export stopped.", "L'exportation s'est arrêtée."),
    ("ErrorCopyKept", "The copy is kept in {0}.", "La copie est conservée dans {0}."),
    ("ErrorCopyAndLogKept", "The copy and a log of the commands (remote-control.log) are kept in {0}.", "La copie et un journal des commandes (remote-control.log) sont conservés dans {0}."),
    ("SettingsWriteLog", "_Write a log of the commands", "É_crire un journal des commandes"),
    ("SettingsWriteLogHelp", "Each export writes remote-control.log to its temporary folder, with every command and reply. For diagnosis. It is deleted with the folder at the next export.",
     "Chaque exportation écrit remote-control.log dans son dossier temporaire, avec chaque commande et réponse. Pour le diagnostic. Il est supprimé avec le dossier à l'exportation suivante."),
    ("ImageCamera", "Camera {0}", "Caméra {0}"),
    ("ImageExported", "Exported {0}", "Exportée le {0}"),
    ("ImageNoPlace", "No time", "Sans temps"),
    ("ImageNotInImage", "{0} not in the image", "{0} hors de l'image"),
    ("ImageApproximate", "{0} approximate (dashed)", "{0} approximatif (pointillé)"),
    ("SettingsTitle", "Settings", "Paramètres"),
    ("SettingsClose", "Close", "Fermer"),
    ("SettingsFolders", "Folders", "Dossiers"),
    ("SettingsResultsFolder", "_Results folder", "Dossier des _résultats"),
    ("SettingsResultsFolderHelp", "The folder with the FinishLynx result files (.lif).", "Le dossier des fichiers de résultats FinishLynx (.lif)."),
    ("SettingsEventsFolder", "_Events folder", "Dossier des _épreuves"),
    ("SettingsEventsFolderHelp", "The folder with the event files (.evn) and their images (.i01, .i02, …). Often the same as the results folder.",
     "Le dossier des fichiers d'épreuve (.evn) et de leurs images (.i01, .i02, …). Souvent le même que le dossier des résultats."),
    ("SettingsOutputFolder", "_Output folder", "Dossier de _sortie"),
    ("SettingsOutputFolderHelp", "Where the finished images go.", "L'endroit où vont les images terminées."),
    ("Browse", "Browse…", "Parcourir…"),
    ("SettingsLynx", "FinishLynx remote control", "Contrôle à distance de FinishLynx"),
    ("SettingsLynxHelp", "A second FinishLynx that makes the images, not the one used for scoring. Turn on its remote control (TCP) on this port.",
     "Un deuxième FinishLynx qui crée les images, pas celui qui sert au pointage. Activez son contrôle à distance (TCP) sur ce port."),
    ("SettingsHost", "_Host", "_Hôte"),
    ("SettingsPort", "_Port", "_Port"),
    ("SettingsTest", "_Test", "_Tester"),
    ("TestRunning", "Connecting…", "Connexion…"),
    ("TestOk", "Connected. FinishLynx replied {0}", "Connecté. FinishLynx a répondu {0}"),
    ("TestError", "Connected, but FinishLynx replied {0}.", "Connecté, mais FinishLynx a répondu {0}."),
    ("SettingsCommand", "Co_mmand", "Co_mmande"),
    ("SettingsSend", "_Send", "_Envoyer"),
    ("SettingsCommandHelp", "For checks and diagnosis: sends one remote-control command to FinishLynx as typed, and shows the reply.",
     "Pour les vérifications et le diagnostic. Envoie une commande de contrôle à distance à FinishLynx telle quelle, et affiche la réponse."),
    ("TestFailed", "Could not connect. {0}", "Connexion impossible. {0}"),
    ("PortInvalid", "The port is a number from 1 to 65535.", "Le port est un nombre de 1 à 65535."),
    ("SettingsTemporary", "Temporary folder", "Dossier temporaire"),
    ("SettingsTemporaryFolder", "Temporary _folder", "_Dossier temporaire"),
    ("SettingsTemporaryHelp", "Where races are copied for FinishLynx. Leave empty for the default folder ({0}).",
     "L'endroit où les courses sont copiées pour FinishLynx. Laissez vide pour le dossier par défaut ({0})."),
    ("SettingsTemporaryForLynx", "Folder as FinishLynx _sees it", "Dossier _vu par FinishLynx"),
    ("SettingsTemporaryForLynxHelp",
     "Leave empty when this app runs on the FinishLynx computer. Otherwise the temporary folder must be a folder both computers reach, and this is its path on the FinishLynx computer, for example C:\\Lynx\\FinishImageTmp.",
     "Laissez vide si cette application tourne sur l'ordinateur FinishLynx. Sinon, le dossier temporaire doit être un dossier que les deux ordinateurs atteignent, et ceci est son chemin sur l'ordinateur FinishLynx."),
    ("SettingsImage", "Image", "Image"),
    ("SettingsCrop", "_Crop around the finish", "_Rogner autour de l'arrivée"),
    ("SettingsFull", "F_ull image", "Image _complète"),
    ("SettingsMargin", "_Margin (pixels)", "_Marge (pixels)"),
    ("SettingsMarginHelp", "Pixels kept on each side of the first and last finish lines.", "Pixels conservés de chaque côté de la première et de la dernière ligne d'arrivée."),
    ("SettingsLineColour", "_Line colour", "_Couleur de la ligne"),
    ("SettingsLineColourHelp", "A colour as #RRGGBB, or click a swatch.", "Une couleur en #RRGGBB, ou cliquez sur une pastille."),
    ("LineColourInvalid", "The colour is six hexadecimal digits, for example #FFE000.", "La couleur compte six chiffres hexadécimaux, par exemple #FFE000."),
    ("SettingsLineOutline", "Dark _outline on each side of the line", "C_ontour foncé de chaque côté de la ligne"),
    ("SettingsLineOutlineHelp", "Makes the line easy to see on ice and on dark suits. Without it, the frames beside the line stay visible.",
     "Rend la ligne facile à voir sur la glace et sur les combinaisons foncées. Sans contour, les images à côté de la ligne restent visibles."),
    ("MarginInvalid", "The margin is a number from 0 to 10000.", "La marge est un nombre de 0 à 10000."),
    ("AboutTitle", "About Finish Image Exporter", "À propos de l'Exportateur d'images d'arrivée"),
    ("AboutVersion", "Version", "Version"),
    ("AboutDescription", "Makes finish images of FinishLynx races, with a line at each skater's finish time.",
     "Crée des images d'arrivée des courses FinishLynx, avec une ligne au temps d'arrivée de chaque patineur."),
    ("Close", "Close", "Fermer"),
]

HEADER = """<?xml version="1.0" encoding="utf-8"?>
<!-- Made by etc/strings.py. Edit the table there, not this file. -->
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
"""

def write(path, column):
    keys = [row[0] for row in S]
    assert len(keys) == len(set(keys)), "duplicate key"
    with open(path, "w", encoding="utf-8") as f:
        f.write(HEADER)
        for row in S:
            f.write(f'  <data name="{row[0]}" xml:space="preserve"><value>{escape(row[column])}</value></data>\n')
        f.write("</root>\n")

root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "FinishImageExporter.App", "Localization")
write(os.path.join(root, "Strings.resx"), 1)
write(os.path.join(root, "Strings.fr.resx"), 2)
