using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace MoveToNamedFolder
{
    internal static class Lang
    {
        internal static readonly string[] Keys = new string[]
        {
            "menu", "help", "existsTitle", "existsText", "add", "create", "cancel",
            "blockTitle", "blockText", "conflictTitle", "conflictText", "replace", "keep", "skip", "applyAll",
            "doneTitle", "doneText", "partialText", "noneText", "failList",
            "installTitle", "installText", "language", "auto", "install", "uninstall",
            "installed", "uninstalled", "uninstallAsk", "errorTitle", "close", "changeLangHint"
        };

        internal static readonly string[][] Choices = new string[][]
        {
            new string[] { "fr", "Français" },
            new string[] { "en", "English" },
            new string[] { "es", "Español" },
            new string[] { "de", "Deutsch" },
            new string[] { "it", "Italiano" },
            new string[] { "pt", "Português" },
            new string[] { "pt-BR", "Português (Brasil)" },
            new string[] { "nl", "Nederlands" },
            new string[] { "pl", "Polski" },
            new string[] { "ru", "Русский" },
            new string[] { "uk", "Українська" },
            new string[] { "sv", "Svenska" },
            new string[] { "da", "Dansk" },
            new string[] { "nb", "Norsk" },
            new string[] { "fi", "Suomi" },
            new string[] { "cs", "Čeština" },
            new string[] { "ro", "Română" },
            new string[] { "hu", "Magyar" },
            new string[] { "tr", "Türkçe" },
            new string[] { "el", "Ελληνικά" },
            new string[] { "ja", "日本語" },
            new string[] { "ko", "한국어" },
            new string[] { "zh", "中文(简体)" },
            new string[] { "zh-TW", "中文(繁體)" },
            new string[] { "ar", "العربية" }
        };

        static Dictionary<string, string[]> map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        internal static readonly List<string> Problems = new List<string>();

        static Lang()
        {
            try
            {
                Load();
            }
            catch (Exception ex)
            {
                Problems.Add(ex.Message);
            }
        }

        static void Add(string lang, string[] values)
        {
            if (values == null || values.Length != Keys.Length)
            {
                Problems.Add(lang + ":" + (values == null ? 0 : values.Length));
                return;
            }
            map[lang] = values;
        }

        internal static bool Has(string lang)
        {
            return lang != null && map.ContainsKey(lang);
        }

        public static string MapCulture(string name)
        {
            if (string.IsNullOrEmpty(name)) return "en";
            string n = name.Replace('_', '-');
            if (Has(n)) return n;
            string lower = n.ToLowerInvariant();
            if (lower.StartsWith("zh"))
            {
                if (lower.IndexOf("tw") >= 0 || lower.IndexOf("hk") >= 0 || lower.IndexOf("mo") >= 0 || lower.IndexOf("hant") >= 0)
                    return Has("zh-TW") ? "zh-TW" : "zh";
                return Has("zh") ? "zh" : "en";
            }
            if (lower.StartsWith("pt-br")) return Has("pt-BR") ? "pt-BR" : "pt";
            if (lower.StartsWith("pt")) return Has("pt") ? "pt" : "en";
            if (lower.StartsWith("nb") || lower.StartsWith("nn") || lower.StartsWith("no"))
                return Has("nb") ? "nb" : "en";
            string two = lower.Length >= 2 ? lower.Substring(0, 2) : lower;
            if (Has(two)) return two;
            return "en";
        }

        public static string ReadPreference()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\MoveToNamedFolder"))
                {
                    if (k == null) return "auto";
                    string v = k.GetValue("Language") as string;
                    if (string.IsNullOrEmpty(v)) return "auto";
                    return v;
                }
            }
            catch
            {
                return "auto";
            }
        }

        public static void WritePreference(string code)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\MoveToNamedFolder"))
            {
                k.SetValue("Language", string.IsNullOrEmpty(code) ? "auto" : code);
            }
        }

        public static string Current()
        {
            try
            {
                return MapCulture(CultureInfo.CurrentUICulture.Name);
            }
            catch
            {
                return "en";
            }
        }

        public static string T(string key)
        {
            return T(Current(), key);
        }

        public static string T(string lang, string key)
        {
            string[] values;
            if (lang == null || !map.TryGetValue(lang, out values))
            {
                if (!map.TryGetValue("en", out values)) return key;
            }
            for (int i = 0; i < Keys.Length; i++)
            {
                if (Keys[i] == key) return values[i];
            }
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return Format(Current(), key, args);
        }

        public static string Format(string lang, string key, params object[] args)
        {
            string s = T(lang, key);
            if (args == null || args.Length == 0) return s;
            try
            {
                return string.Format(s, args);
            }
            catch
            {
                return s;
            }
        }

        static void Load()
        {
            Add("fr", new string[]
            {
                "Déplacer vers le dossier \"{0}\"",
                "Crée ce dossier ici et y déplace les fichiers sélectionnés.",
                "Le dossier existe déjà",
                "Le dossier « {0} » existe déjà à cet endroit. Voulez-vous y ajouter les fichiers, ou créer un nouveau dossier ?",
                "Ajouter à ce dossier",
                "Créer le dossier « {0} »",
                "Annuler",
                "Ce nom est déjà pris",
                "Un fichier nommé « {0} » existe déjà. Un dossier ne peut pas porter le même nom. Voulez-vous créer le dossier « {1} » ?",
                "Fichier déjà présent",
                "« {0} » existe déjà dans le dossier de destination.",
                "Remplacer",
                "Garder les deux",
                "Ignorer",
                "Appliquer à tous les fichiers",
                "Déplacement terminé",
                "{0} fichier(s) déplacé(s) dans « {1} ».",
                "{0} fichier(s) déplacé(s) dans « {1} ». {2} fichier(s) n'ont pas pu être déplacés.",
                "Aucun fichier n'a été déplacé.",
                "Fichiers non déplacés :",
                "Folderize",
                "L'installation est terminée!\n\nPour utiliser Folderize :\n\n1. Sélectionnez un ou plusieurs fichiers dans l'explorateur.\n2. Cliquez avec le bouton droit de la souris sur l'un des fichiers sélectionnés.\n3. Cliquez sur la commande de Folderize dans le menu contextuel.\n\nSi les commandes de Folderize n'apparaissent pas dans le menu contextuel, fermez l'explorateur de fichiers, puis relancez-le.",
                "Langue",
                "Automatique (langue de Windows)",
                "Installer",
                "Désinstaller",
                "L'installation est terminée!\n\nPour utiliser Folderize :\n\n1. Sélectionnez un ou plusieurs fichiers dans l'explorateur.\n2. Cliquez avec le bouton droit de la souris sur l'un des fichiers sélectionnés.\n3. Cliquez sur la commande de Folderize dans le menu contextuel.\n\nSi les commandes de Folderize n'apparaissent pas dans le menu contextuel, fermez l'explorateur de fichiers, puis relancez-le.",
                "La commande a été retirée du menu contextuel.",
                "Retirer cette commande du menu contextuel ?",
                "Déplacement impossible",
                "Fermer",
                "Choisissez la langue d'affichage des options de Folderize dans le menu contextuel."
            });

            Add("en", new string[]
            {
                "Move to the \"{0}\" folder",
                "Creates this folder here and moves the selected files into it.",
                "Folder already exists",
                "The folder \"{0}\" already exists here. Add the files to it, or create a new folder?",
                "Add to this folder",
                "Create the folder \"{0}\"",
                "Cancel",
                "That name is already used",
                "A file named \"{0}\" already exists, so a folder cannot use that name. Create the folder \"{1}\" instead?",
                "File already exists",
                "\"{0}\" is already in the destination folder.",
                "Replace",
                "Keep both",
                "Skip",
                "Apply to all files",
                "Move finished",
                "Moved {0} file(s) into \"{1}\".",
                "Moved {0} file(s) into \"{1}\". {2} file(s) could not be moved.",
                "No file was moved.",
                "Files not moved:",
                "Folderize",
                "This adds a command to the file context menu. The command uses the name of the file you right-click, without its extension. A folder with that name is created in the same place, and the selected files are moved into it. They do not stay in the original location. If that folder already exists, you can add the files to it or create a new folder named \"name (1)\".",
                "Language",
                "Automatic (Windows language)",
                "Install",
                "Uninstall",
                "The command is installed.\nRight-click a file to see it.\nIf it does not appear, close File Explorer and open it again.",
                "The command was removed from the context menu.",
                "Remove this command from the context menu?",
                "Could not move the files",
                "Close",
                "Choose the language of the Folderize options in the context menu."
            });

            Add("es", new string[]
            {
                "Mover a la carpeta \"{0}\"",
                "Crea esta carpeta aquí y mueve a ella los archivos seleccionados.",
                "La carpeta ya existe",
                "La carpeta « {0} » ya existe aquí. ¿Quiere añadir los archivos o crear una carpeta nueva?",
                "Añadir a esta carpeta",
                "Crear la carpeta « {0} »",
                "Cancelar",
                "Ese nombre ya está en uso",
                "Ya existe un archivo llamado « {0} ». Una carpeta no puede tener el mismo nombre. ¿Crear la carpeta « {1} »?",
                "El archivo ya existe",
                "« {0} » ya está en la carpeta de destino.",
                "Reemplazar",
                "Conservar ambos",
                "Omitir",
                "Aplicar a todos los archivos",
                "Movimiento terminado",
                "Se movieron {0} archivo(s) a « {1} ».",
                "Se movieron {0} archivo(s) a « {1} ». {2} archivo(s) no se pudieron mover.",
                "No se movió ningún archivo.",
                "Archivos no movidos:",
                "Folderize",
                "Esto añade un comando al menú contextual de los archivos. El comando usa el nombre del archivo sobre el que hace clic derecho, sin la extensión. Se crea una carpeta con ese nombre en el mismo lugar y los archivos seleccionados se mueven dentro. No permanecen en el lugar original. Si la carpeta ya existe, puede añadir los archivos o crear una carpeta nueva llamada « nombre (1) ».",
                "Idioma",
                "Automático (idioma de Windows)",
                "Instalar",
                "Desinstalar",
                "El comando está instalado.\nHaga clic derecho en un archivo para verlo.\nSi no aparece, cierre el Explorador de archivos y ábralo de nuevo.",
                "El comando se quitó del menú contextual.",
                "¿Quitar este comando del menú contextual?",
                "No se pudieron mover los archivos",
                "Cerrar",
                "Elija el idioma de las opciones de Folderize en el menú contextual."
            });

            Add("de", new string[]
            {
                "In den Ordner \"{0}\" verschieben",
                "Erstellt diesen Ordner hier und verschiebt die ausgewählten Dateien hinein.",
                "Ordner ist bereits vorhanden",
                "Der Ordner „{0}“ ist hier bereits vorhanden. Dateien hinzufügen oder einen neuen Ordner erstellen?",
                "Zu diesem Ordner hinzufügen",
                "Ordner „{0}“ erstellen",
                "Abbrechen",
                "Dieser Name wird bereits verwendet",
                "Eine Datei namens „{0}“ ist bereits vorhanden. Ein Ordner kann nicht denselben Namen haben. Ordner „{1}“ erstellen?",
                "Datei ist bereits vorhanden",
                "„{0}“ ist im Zielordner bereits vorhanden.",
                "Ersetzen",
                "Beide behalten",
                "Überspringen",
                "Auf alle Dateien anwenden",
                "Verschieben abgeschlossen",
                "{0} Datei(en) nach „{1}“ verschoben.",
                "{0} Datei(en) nach „{1}“ verschoben. {2} Datei(en) konnten nicht verschoben werden.",
                "Es wurde keine Datei verschoben.",
                "Nicht verschobene Dateien:",
                "Folderize",
                "Dies fügt dem Kontextmenü von Dateien einen Befehl hinzu. Der Befehl verwendet den Namen der Datei, auf die Sie mit der rechten Maustaste klicken, ohne Erweiterung. Ein Ordner mit diesem Namen wird am selben Ort erstellt, und die ausgewählten Dateien werden hineingeschoben. Sie bleiben nicht am ursprünglichen Ort. Wenn der Ordner schon vorhanden ist, können Sie die Dateien hinzufügen oder einen neuen Ordner namens „Name (1)“ erstellen.",
                "Sprache",
                "Automatisch (Windows-Sprache)",
                "Installieren",
                "Deinstallieren",
                "Der Befehl ist installiert.\nKlicken Sie mit der rechten Maustaste auf eine Datei, um ihn zu sehen.\nWenn er nicht erscheint, schließen Sie den Explorer und öffnen Sie ihn erneut.",
                "Der Befehl wurde aus dem Kontextmenü entfernt.",
                "Diesen Befehl aus dem Kontextmenü entfernen?",
                "Verschieben nicht möglich",
                "Schließen",
                "Wählen Sie die Sprache der Folderize-Optionen im Kontextmenü."
            });

            Add("it", new string[]
            {
                "Sposta nella cartella \"{0}\"",
                "Crea questa cartella qui e ci sposta i file selezionati.",
                "La cartella esiste già",
                "La cartella « {0} » esiste già qui. Aggiungere i file oppure creare una nuova cartella?",
                "Aggiungi a questa cartella",
                "Crea la cartella « {0} »",
                "Annulla",
                "Questo nome è già usato",
                "Esiste già un file chiamato « {0} ». Una cartella non può avere lo stesso nome. Creare la cartella « {1} »?",
                "Il file esiste già",
                "« {0} » è già nella cartella di destinazione.",
                "Sostituisci",
                "Tieni entrambi",
                "Ignora",
                "Applica a tutti i file",
                "Spostamento completato",
                "{0} file spostati in « {1} ».",
                "{0} file spostati in « {1} ». {2} file non sono stati spostati.",
                "Nessun file è stato spostato.",
                "File non spostati:",
                "Folderize",
                "Aggiunge un comando al menu contestuale dei file. Il comando usa il nome del file su cui fai clic destro, senza estensione. Una cartella con quel nome viene creata nello stesso punto e i file selezionati vengono spostati al suo interno. Non restano nella posizione originale. Se la cartella esiste già, puoi aggiungere i file oppure crearne una nuova chiamata « nome (1) ».",
                "Lingua",
                "Automatico (lingua di Windows)",
                "Installa",
                "Disinstalla",
                "Il comando è installato.\nFai clic destro su un file per vederlo.\nSe non compare, chiudi Esplora file e riaprilo.",
                "Il comando è stato rimosso dal menu contestuale.",
                "Rimuovere questo comando dal menu contestuale?",
                "Impossibile spostare i file",
                "Chiudi",
                "Scegli la lingua delle opzioni di Folderize nel menu contestuale."
            });

            Add("pt", new string[]
            {
                "Mover para a pasta \"{0}\"",
                "Cria esta pasta aqui e move os ficheiros selecionados para dentro dela.",
                "A pasta já existe",
                "A pasta « {0} » já existe aqui. Adicionar os ficheiros ou criar uma pasta nova?",
                "Adicionar a esta pasta",
                "Criar a pasta « {0} »",
                "Cancelar",
                "Este nome já está a ser usado",
                "Já existe um ficheiro chamado « {0} ». Uma pasta não pode ter o mesmo nome. Criar a pasta « {1} »?",
                "O ficheiro já existe",
                "« {0} » já está na pasta de destino.",
                "Substituir",
                "Manter ambos",
                "Ignorar",
                "Aplicar a todos os ficheiros",
                "Movimentação concluída",
                "{0} ficheiro(s) movido(s) para « {1} ».",
                "{0} ficheiro(s) movido(s) para « {1} ». {2} ficheiro(s) não puderam ser movidos.",
                "Nenhum ficheiro foi movido.",
                "Ficheiros não movidos:",
                "Folderize",
                "Isto adiciona um comando ao menu de contexto dos ficheiros. O comando usa o nome do ficheiro em que clica com o botão direito, sem a extensão. É criada uma pasta com esse nome no mesmo local e os ficheiros selecionados são movidos para dentro dela. Não ficam no local original. Se a pasta já existir, pode adicionar os ficheiros ou criar uma pasta nova chamada « nome (1) ».",
                "Idioma",
                "Automático (idioma do Windows)",
                "Instalar",
                "Desinstalar",
                "O comando está instalado.\nClique com o botão direito num ficheiro para o ver.\nSe não aparecer, feche o Explorador de Ficheiros e abra-o outra vez.",
                "O comando foi removido do menu de contexto.",
                "Remover este comando do menu de contexto?",
                "Não foi possível mover os ficheiros",
                "Fechar",
                "Escolha o idioma das opções do Folderize no menu de contexto.",
            });

            Add("pt-BR", new string[]
            {
                "Mover para a pasta \"{0}\"",
                "Cria esta pasta aqui e move os arquivos selecionados para dentro dela.",
                "A pasta já existe",
                "A pasta « {0} » já existe aqui. Adicionar os arquivos ou criar uma pasta nova?",
                "Adicionar a esta pasta",
                "Criar a pasta « {0} »",
                "Cancelar",
                "Este nome já está em uso",
                "Já existe um arquivo chamado « {0} ». Uma pasta não pode ter o mesmo nome. Criar a pasta « {1} »?",
                "O arquivo já existe",
                "« {0} » já está na pasta de destino.",
                "Substituir",
                "Manter os dois",
                "Ignorar",
                "Aplicar a todos os arquivos",
                "Movimentação concluída",
                "{0} arquivo(s) movido(s) para « {1} ».",
                "{0} arquivo(s) movido(s) para « {1} ». {2} arquivo(s) não puderam ser movidos.",
                "Nenhum arquivo foi movido.",
                "Arquivos não movidos:",
                "Folderize",
                "Isto adiciona um comando ao menu de contexto dos arquivos. O comando usa o nome do arquivo em que você clica com o botão direito, sem a extensão. Uma pasta com esse nome é criada no mesmo lugar e os arquivos selecionados são movidos para dentro dela. Eles não ficam no local original. Se a pasta já existir, você pode adicionar os arquivos ou criar uma pasta nova chamada « nome (1) ».",
                "Idioma",
                "Automático (idioma do Windows)",
                "Instalar",
                "Desinstalar",
                "O comando está instalado.\nClique com o botão direito em um arquivo para vê-lo.\nSe não aparecer, feche o Explorador de Arquivos e abra-o de novo.",
                "O comando foi removido do menu de contexto.",
                "Remover este comando do menu de contexto?",
                "Não foi possível mover os arquivos",
                "Fechar",
                "Escolha o idioma das opções do Folderize no menu de contexto.",
            });

            Add("nl", new string[]
            {
                "Verplaatsen naar de map \"{0}\"",
                "Maakt deze map hier en verplaatst de geselecteerde bestanden ernaartoe.",
                "De map bestaat al",
                "De map '{0}' bestaat hier al. Bestanden toevoegen of een nieuwe map maken?",
                "Toevoegen aan deze map",
                "Map '{0}' maken",
                "Annuleren",
                "Deze naam is al in gebruik",
                "Er bestaat al een bestand met de naam '{0}'. Een map kan niet dezelfde naam hebben. Map '{1}' maken?",
                "Bestand bestaat al",
                "'{0}' staat al in de doelmap.",
                "Vervangen",
                "Beide bewaren",
                "Overslaan",
                "Toepassen op alle bestanden",
                "Verplaatsen voltooid",
                "{0} bestand(en) verplaatst naar '{1}'.",
                "{0} bestand(en) verplaatst naar '{1}'. {2} bestand(en) konden niet worden verplaatst.",
                "Er is geen bestand verplaatst.",
                "Niet verplaatste bestanden:",
                "Folderize",
                "Dit voegt een opdracht toe aan het contextmenu van bestanden. De opdracht gebruikt de naam van het bestand waarop u met de rechtermuisknop klikt, zonder extensie. Er wordt een map met die naam op dezelfde plek gemaakt en de geselecteerde bestanden worden ernaartoe verplaatst. Ze blijven niet op de oorspronkelijke plek. Als de map al bestaat, kunt u de bestanden toevoegen of een nieuwe map maken met de naam 'naam (1)'.",
                "Taal",
                "Automatisch (Windows-taal)",
                "Installeren",
                "Verwijderen",
                "De opdracht is geïnstalleerd.\nKlik met de rechtermuisknop op een bestand om hem te zien.\nAls hij niet verschijnt, sluit Verkenner en open hem opnieuw.",
                "De opdracht is uit het contextmenu verwijderd.",
                "Deze opdracht uit het contextmenu verwijderen?",
                "Verplaatsen is mislukt",
                "Sluiten",
                "Kies de taal van de Folderize-opties in het contextmenu."
            });

            Add("pl", new string[]
            {
                "Przenieś do folderu \"{0}\"",
                "Tworzy ten folder w tym miejscu i przenosi do niego zaznaczone pliki.",
                "Folder już istnieje",
                "Folder „{0}” już tu istnieje. Dodać pliki czy utworzyć nowy folder?",
                "Dodaj do tego folderu",
                "Utwórz folder „{0}”",
                "Anuluj",
                "Ta nazwa jest już używana",
                "Plik o nazwie „{0}” już istnieje. Folder nie może mieć tej samej nazwy. Utworzyć folder „{1}”?",
                "Plik już istnieje",
                "„{0}” jest już w folderze docelowym.",
                "Zastąp",
                "Zachowaj oba",
                "Pomiń",
                "Zastosuj do wszystkich plików",
                "Przenoszenie zakończone",
                "Przeniesiono {0} plik(ów) do „{1}”.",
                "Przeniesiono {0} plik(ów) do „{1}”. {2} plik(ów) nie udało się przenieść.",
                "Nie przeniesiono żadnego pliku.",
                "Pliki, których nie przeniesiono:",
                "Folderize",
                "Dodaje polecenie do menu kontekstowego plików. Polecenie używa nazwy pliku, który klikniesz prawym przyciskiem, bez rozszerzenia. W tym samym miejscu tworzony jest folder o tej nazwie, a zaznaczone pliki są do niego przenoszone. Nie zostają w pierwotnym miejscu. Jeśli folder już istnieje, możesz dodać do niego pliki albo utworzyć nowy o nazwie „nazwa (1)”.",
                "Język",
                "Automatycznie (język systemu Windows)",
                "Zainstaluj",
                "Odinstaluj",
                "Polecenie jest zainstalowane.\nKliknij plik prawym przyciskiem, aby je zobaczyć.\nJeśli się nie pojawi, zamknij Eksplorator plików i otwórz go ponownie.",
                "Polecenie zostało usunięte z menu kontekstowego.",
                "Usunąć to polecenie z menu kontekstowego?",
                "Nie można przenieść plików",
                "Zamknij",
                "Wybierz język opcji Folderize w menu kontekstowym."
            });

            Add("ru", new string[]
            {
                "Переместить в папку \"{0}\"",
                "Создаёт эту папку здесь и перемещает в неё выбранные файлы.",
                "Папка уже существует",
                "Папка « {0} » уже есть в этом месте. Добавить файлы в неё или создать новую папку?",
                "Добавить в эту папку",
                "Создать папку « {0} »",
                "Отмена",
                "Это имя уже занято",
                "Файл с именем « {0} » уже существует. Папка не может иметь то же имя. Создать папку « {1} »?",
                "Файл уже существует",
                "« {0} » уже есть в папке назначения.",
                "Заменить",
                "Оставить оба",
                "Пропустить",
                "Применить ко всем файлам",
                "Перемещение завершено",
                "Перемещено файлов: {0}, в папку « {1} ».",
                "Перемещено файлов: {0}, в папку « {1} ». Не удалось переместить: {2}.",
                "Ни один файл не был перемещён.",
                "Не перемещённые файлы:",
                "Folderize",
                "Добавляет команду в контекстное меню файлов. Команда использует имя файла, по которому вы щёлкнули правой кнопкой, без расширения. В том же месте создаётся папка с этим именем, и выбранные файлы перемещаются в неё. На прежнем месте они не остаются. Если папка уже есть, можно добавить файлы в неё или создать новую с именем « имя (1) ».",
                "Язык",
                "Автоматически (язык Windows)",
                "Установить",
                "Удалить",
                "Команда установлена.\nЩёлкните файл правой кнопкой, чтобы её увидеть.\nЕсли она не появилась, закройте Проводник и откройте его снова.",
                "Команда удалена из контекстного меню.",
                "Удалить эту команду из контекстного меню?",
                "Не удалось переместить файлы",
                "Закрыть",
                "Выберите язык пунктов Folderize в контекстном меню."
            });

            Add("uk", new string[]
            {
                "Перемістити до папки \"{0}\"",
                "Створює цю папку тут і переміщує до неї вибрані файли.",
                "Папка вже існує",
                "Папка « {0} » уже є в цьому місці. Додати файли до неї чи створити нову папку?",
                "Додати до цієї папки",
                "Створити папку « {0} »",
                "Скасувати",
                "Це ім’я вже зайняте",
                "Файл з іменем « {0} » уже існує. Папка не може мати те саме ім’я. Створити папку « {1} »?",
                "Файл уже існує",
                "« {0} » уже є в папці призначення.",
                "Замінити",
                "Залишити обидва",
                "Пропустити",
                "Застосувати до всіх файлів",
                "Переміщення завершено",
                "Переміщено файлів: {0}, до папки « {1} ».",
                "Переміщено файлів: {0}, до папки « {1} ». Не вдалося перемістити: {2}.",
                "Жоден файл не переміщено.",
                "Файли, які не переміщено:",
                "Folderize",
                "Додає команду до контекстного меню файлів. Команда використовує ім’я файлу, на якому ви клацнули правою кнопкою, без розширення. У тому самому місці створюється папка з цим іменем, і вибрані файли переміщуються до неї. На попередньому місці вони не лишаються. Якщо папка вже є, можна додати файли до неї або створити нову з іменем « ім’я (1) ».",
                "Мова",
                "Автоматично (мова Windows)",
                "Установити",
                "Видалити",
                "Команду встановлено.\nКлацніть файл правою кнопкою, щоб її побачити.\nЯкщо вона не з’явилася, закрийте Провідник і відкрийте його знову.",
                "Команду видалено з контекстного меню.",
                "Видалити цю команду з контекстного меню?",
                "Не вдалося перемістити файли",
                "Закрити",
                "Виберіть мову пунктів Folderize в контекстному меню."
            });

            Add("sv", new string[]
            {
                "Flytta till mappen \"{0}\"",
                "Skapar den här mappen här och flyttar de markerade filerna till den.",
                "Mappen finns redan",
                "Mappen \"{0}\" finns redan här. Vill du lägga till filerna eller skapa en ny mapp?",
                "Lägg till i den här mappen",
                "Skapa mappen \"{0}\"",
                "Avbryt",
                "Namnet används redan",
                "En fil med namnet \"{0}\" finns redan. En mapp kan inte ha samma namn. Skapa mappen \"{1}\"?",
                "Filen finns redan",
                "\"{0}\" finns redan i målmappen.",
                "Ersätt",
                "Behåll båda",
                "Hoppa över",
                "Tillämpa på alla filer",
                "Flytten är klar",
                "{0} fil(er) flyttades till \"{1}\".",
                "{0} fil(er) flyttades till \"{1}\". {2} fil(er) kunde inte flyttas.",
                "Ingen fil flyttades.",
                "Filer som inte flyttades:",
                "Folderize",
                "Detta lägger till ett kommando i filernas snabbmeny. Kommandot använder namnet på filen du högerklickar på, utan filtillägg. En mapp med det namnet skapas på samma plats och de markerade filerna flyttas dit. De blir inte kvar på den ursprungliga platsen. Om mappen redan finns kan du lägga till filerna eller skapa en ny mapp med namnet \"namn (1)\".",
                "Språk",
                "Automatiskt (Windows-språk)",
                "Installera",
                "Avinstallera",
                "Kommandot är installerat.\nHögerklicka på en fil för att se det.\nOm det inte syns, stäng Utforskaren och öppna den igen.",
                "Kommandot togs bort från snabbmenyn.",
                "Ta bort det här kommandot från snabbmenyn?",
                "Det gick inte att flytta filerna",
                "Stäng",
                "Välj språk för Folderize-alternativen i snabbmenyn."
            });

            Add("da", new string[]
            {
                "Flyt til mappen \"{0}\"",
                "Opretter denne mappe her og flytter de valgte filer ind i den.",
                "Mappen findes allerede",
                "Mappen \"{0}\" findes allerede her. Vil du lægge filerne i den eller oprette en ny mappe?",
                "Læg i denne mappe",
                "Opret mappen \"{0}\"",
                "Annuller",
                "Navnet er allerede i brug",
                "Der findes allerede en fil med navnet \"{0}\". En mappe kan ikke have det samme navn. Opret mappen \"{1}\"?",
                "Filen findes allerede",
                "\"{0}\" findes allerede i destinationsmappen.",
                "Erstat",
                "Behold begge",
                "Spring over",
                "Anvend på alle filer",
                "Flytning fuldført",
                "{0} fil(er) blev flyttet til \"{1}\".",
                "{0} fil(er) blev flyttet til \"{1}\". {2} fil(er) kunne ikke flyttes.",
                "Ingen filer blev flyttet.",
                "Filer der ikke blev flyttet:",
                "Folderize",
                "Dette føjer en kommando til filernes genvejsmenu. Kommandoen bruger navnet på den fil, du højreklikker på, uden filendelse. En mappe med det navn oprettes samme sted, og de valgte filer flyttes derind. De bliver ikke på den oprindelige placering. Hvis mappen allerede findes, kan du lægge filerne i den eller oprette en ny mappe med navnet \"navn (1)\".",
                "Sprog",
                "Automatisk (Windows-sprog)",
                "Installer",
                "Fjern",
                "Kommandoen er installeret.\nHøjreklik på en fil for at se den.\nHvis den ikke vises, skal du lukke Stifinder og åbne den igen.",
                "Kommandoen blev fjernet fra genvejsmenuen.",
                "Fjerne denne kommando fra genvejsmenuen?",
                "Filerne kunne ikke flyttes",
                "Luk",
                "Vælg sproget for Folderize-punkterne i genvejsmenuen."
            });

            Add("nb", new string[]
            {
                "Flytt til mappen \"{0}\"",
                "Oppretter denne mappen her og flytter de valgte filene inn i den.",
                "Mappen finnes allerede",
                "Mappen « {0} » finnes allerede her. Vil du legge filene i den eller opprette en ny mappe?",
                "Legg i denne mappen",
                "Opprett mappen « {0} »",
                "Avbryt",
                "Navnet er allerede i bruk",
                "Det finnes allerede en fil med navnet « {0} ». En mappe kan ikke ha samme navn. Opprette mappen « {1} »?",
                "Filen finnes allerede",
                "« {0} » finnes allerede i målmappen.",
                "Erstatt",
                "Behold begge",
                "Hopp over",
                "Bruk på alle filer",
                "Flytting fullført",
                "{0} fil(er) ble flyttet til « {1} ».",
                "{0} fil(er) ble flyttet til « {1} ». {2} fil(er) kunne ikke flyttes.",
                "Ingen filer ble flyttet.",
                "Filer som ikke ble flyttet:",
                "Folderize",
                "Dette legger til en kommando i hurtigmenyen for filer. Kommandoen bruker navnet på filen du høyreklikker, uten filendelse. En mappe med det navnet opprettes på samme sted, og de valgte filene flyttes dit. De blir ikke liggende på det opprinnelige stedet. Hvis mappen allerede finnes, kan du legge filene i den eller opprette en ny mappe kalt « navn (1) ».",
                "Språk",
                "Automatisk (Windows-språk)",
                "Installer",
                "Avinstaller",
                "Kommandoen er installert.\nHøyreklikk en fil for å se den.\nHvis den ikke vises, lukk Filutforsker og åpne den igjen.",
                "Kommandoen ble fjernet fra hurtigmenyen.",
                "Fjerne denne kommandoen fra hurtigmenyen?",
                "Kunne ikke flytte filene",
                "Lukk",
                "Velg språket for Folderize-valgene i hurtigmenyen."
            });

            Add("fi", new string[]
            {
                "Siirrä kansioon \"{0}\"",
                "Luo tämän kansion tähän ja siirtää valitut tiedostot siihen.",
                "Kansio on jo olemassa",
                "Kansio \"{0}\" on jo tässä. Lisätäänkö tiedostot siihen vai luodaanko uusi kansio?",
                "Lisää tähän kansioon",
                "Luo kansio \"{0}\"",
                "Peruuta",
                "Nimi on jo käytössä",
                "Tiedosto nimeltä \"{0}\" on jo olemassa. Kansiolla ei voi olla samaa nimeä. Luodaanko kansio \"{1}\"?",
                "Tiedosto on jo olemassa",
                "\"{0}\" on jo kohdekansiossa.",
                "Korvaa",
                "Säilytä molemmat",
                "Ohita",
                "Käytä kaikkiin tiedostoihin",
                "Siirto valmis",
                "{0} tiedosto(a) siirrettiin kansioon \"{1}\".",
                "{0} tiedosto(a) siirrettiin kansioon \"{1}\". {2} tiedostoa ei voitu siirtää.",
                "Yhtään tiedostoa ei siirretty.",
                "Tiedostot, joita ei siirretty:",
                "Folderize",
                "Tämä lisää komennon tiedostojen pikavalikkoon. Komento käyttää hiiren kakkospainikkeella napsautetun tiedoston nimeä ilman tunnistetta. Samalle paikalle luodaan samanniminen kansio, ja valitut tiedostot siirretään siihen. Ne eivät jää alkuperäiseen sijaintiin. Jos kansio on jo olemassa, voit lisätä tiedostot siihen tai luoda uuden kansion nimeltä \"nimi (1)\".",
                "Kieli",
                "Automaattinen (Windowsin kieli)",
                "Asenna",
                "Poista asennus",
                "Komento on asennettu.\nAvaa se napsauttamalla tiedostoa hiiren kakkospainikkeella.\nJos sitä ei näy, sulje Resurssienhallinta ja avaa se uudelleen.",
                "Komento poistettiin pikavalikosta.",
                "Poistetaanko tämä komento pikavalikosta?",
                "Tiedostoja ei voitu siirtää",
                "Sulje",
                "Valitse Folderize-kohteiden kieli pikavalikossa."
            });

            Add("cs", new string[]
            {
                "Přesunout do složky \"{0}\"",
                "Vytvoří tuto složku zde a přesune do ní vybrané soubory.",
                "Složka už existuje",
                "Složka „{0}“ tady už je. Přidat soubory, nebo vytvořit novou složku?",
                "Přidat do této složky",
                "Vytvořit složku „{0}“",
                "Zrušit",
                "Tento název se už používá",
                "Soubor s názvem „{0}“ už existuje. Složka nemůže mít stejný název. Vytvořit složku „{1}“?",
                "Soubor už existuje",
                "„{0}“ už v cílové složce je.",
                "Nahradit",
                "Ponechat oba",
                "Přeskočit",
                "Použít na všechny soubory",
                "Přesun dokončen",
                "Přesunuto {0} soubor(ů) do „{1}“.",
                "Přesunuto {0} soubor(ů) do „{1}“. {2} soubor(ů) se nepodařilo přesunout.",
                "Nebyl přesunut žádný soubor.",
                "Nepřesunuté soubory:",
                "Folderize",
                "Přidá příkaz do místní nabídky souborů. Příkaz použije název souboru, na který kliknete pravým tlačítkem, bez přípony. Na stejném místě se vytvoří složka s tímto názvem a vybrané soubory se do ní přesunou. Na původním místě nezůstanou. Pokud složka už existuje, můžete do ní soubory přidat nebo vytvořit novou s názvem „název (1)“.",
                "Jazyk",
                "Automaticky (jazyk Windows)",
                "Nainstalovat",
                "Odinstalovat",
                "Příkaz je nainstalován.\nKlikněte na soubor pravým tlačítkem, abyste ho viděli.\nPokud se neobjeví, zavřete Průzkumník souborů a znovu ho otevřete.",
                "Příkaz byl odebrán z místní nabídky.",
                "Odebrat tento příkaz z místní nabídky?",
                "Soubory se nepodařilo přesunout",
                "Zavřít",
                "Vyberte jazyk položek Folderize v místní nabídce."
            });

            Add("ro", new string[]
            {
                "Mută în folderul \"{0}\"",
                "Creează acest folder aici și mută în el fișierele selectate.",
                "Folderul există deja",
                "Folderul „{0}” există deja aici. Adăugați fișierele sau creați un folder nou?",
                "Adaugă în acest folder",
                "Creează folderul „{0}”",
                "Anulează",
                "Acest nume este deja folosit",
                "Există deja un fișier numit „{0}”. Un folder nu poate avea același nume. Creați folderul „{1}”?",
                "Fișierul există deja",
                "„{0}” este deja în folderul de destinație.",
                "Înlocuiește",
                "Păstrează-le pe ambele",
                "Omite",
                "Aplică la toate fișierele",
                "Mutare terminată",
                "{0} fișier(e) mutate în „{1}”.",
                "{0} fișier(e) mutate în „{1}”. {2} fișier(e) nu au putut fi mutate.",
                "Niciun fișier nu a fost mutat.",
                "Fișiere nemutate:",
                "Folderize",
                "Adaugă o comandă în meniul contextual al fișierelor. Comanda folosește numele fișierului pe care faceți clic dreapta, fără extensie. Un folder cu acest nume este creat în același loc, iar fișierele selectate sunt mutate în el. Nu rămân în locul inițial. Dacă folderul există deja, puteți adăuga fișierele sau crea un folder nou numit „nume (1)”.",
                "Limbă",
                "Automat (limba Windows)",
                "Instalează",
                "Dezinstalează",
                "Comanda este instalată.\nFaceți clic dreapta pe un fișier ca să o vedeți.\nDacă nu apare, închideți Explorer și deschideți-l din nou.",
                "Comanda a fost scoasă din meniul contextual.",
                "Scoateți această comandă din meniul contextual?",
                "Fișierele nu au putut fi mutate",
                "Închide",
                "Alegeți limba opțiunilor Folderize din meniul contextual."
            });

            Add("hu", new string[]
            {
                "Áthelyezés a(z) \"{0}\" mappába",
                "Létrehozza ezt a mappát itt, és áthelyezi bele a kijelölt fájlokat.",
                "A mappa már létezik",
                "A(z) „{0}” mappa már létezik itt. Hozzáadja a fájlokat, vagy új mappát hoz létre?",
                "Hozzáadás ehhez a mappához",
                "„{0}” mappa létrehozása",
                "Mégse",
                "Ez a név már foglalt",
                "Már van egy „{0}” nevű fájl. Egy mappa nem használhatja ugyanazt a nevet. Létrehozza a(z) „{1}” mappát?",
                "A fájl már létezik",
                "A(z) „{0}” már a célmappában van.",
                "Csere",
                "Mindkettő megtartása",
                "Kihagyás",
                "Alkalmazás minden fájlra",
                "Áthelyezés kész",
                "{0} fájl áthelyezve ide: „{1}”.",
                "{0} fájl áthelyezve ide: „{1}”. {2} fájlt nem sikerült áthelyezni.",
                "Egy fájl sem lett áthelyezve.",
                "Át nem helyezett fájlok:",
                "Folderize",
                "Parancsot ad a fájlok helyi menüjéhez. A parancs annak a fájlnak a nevét használja, amelyre a jobb gombbal kattint, kiterjesztés nélkül. Ugyanott létrejön egy ilyen nevű mappa, és a kijelölt fájlok belekerülnek. Az eredeti helyükön nem maradnak. Ha a mappa már létezik, hozzáadhatja a fájlokat, vagy létrehozhat egy újat „név (1)” néven.",
                "Nyelv",
                "Automatikus (a Windows nyelve)",
                "Telepítés",
                "Eltávolítás",
                "A parancs telepítve van.\nKattintson jobb gombbal egy fájlra a megjelenítéséhez.\nHa nem jelenik meg, zárja be a Fájlkezelőt, majd nyissa meg újra.",
                "A parancs el lett távolítva a helyi menüből.",
                "Eltávolítja ezt a parancsot a helyi menüből?",
                "A fájlok áthelyezése nem sikerült",
                "Bezárás",
                "Válassza ki a Folderize parancsainak nyelvét a helyi menüben."
            });

            Add("tr", new string[]
            {
                "\"{0}\" klasörüne taşı",
                "Bu klasörü burada oluşturur ve seçili dosyaları içine taşır.",
                "Klasör zaten var",
                "\"{0}\" klasörü burada zaten var. Dosyalar eklensin mi, yoksa yeni bir klasör mü oluşturulsun?",
                "Bu klasöre ekle",
                "\"{0}\" klasörünü oluştur",
                "İptal",
                "Bu ad kullanılıyor",
                "\"{0}\" adlı bir dosya zaten var. Bir klasör aynı adı kullanamaz. \"{1}\" klasörü oluşturulsun mu?",
                "Dosya zaten var",
                "\"{0}\" hedef klasörde zaten var.",
                "Değiştir",
                "İkisini de tut",
                "Atla",
                "Tüm dosyalara uygula",
                "Taşıma bitti",
                "{0} dosya \"{1}\" klasörüne taşındı.",
                "{0} dosya \"{1}\" klasörüne taşındı. {2} dosya taşınamadı.",
                "Hiçbir dosya taşınmadı.",
                "Taşınamayan dosyalar:",
                "Folderize",
                "Dosyaların sağ tık menüsüne bir komut ekler. Komut, sağ tıkladığınız dosyanın adını uzantısız kullanır. Aynı yerde bu adlı bir klasör oluşturulur ve seçili dosyalar içine taşınır. Eski konumlarında kalmazlar. Klasör zaten varsa dosyaları ekleyebilir veya \"ad (1)\" adlı yeni bir klasör oluşturabilirsiniz.",
                "Dil",
                "Otomatik (Windows dili)",
                "Yükle",
                "Kaldır",
                "Komut yüklendi.\nGörmek için bir dosyaya sağ tıklayın.\nGörünmezse Dosya Gezgini'ni kapatıp yeniden açın.",
                "Komut sağ tık menüsünden kaldırıldı.",
                "Bu komut sağ tık menüsünden kaldırılsın mı?",
                "Dosyalar taşınamadı",
                "Kapat",
                "Bağlam menüsündeki Folderize seçeneklerinin dilini seçin."
            });

            Add("el", new string[]
            {
                "Μετακίνηση στον φάκελο \"{0}\"",
                "Δημιουργεί αυτόν τον φάκελο εδώ και μετακινεί μέσα του τα επιλεγμένα αρχεία.",
                "Ο φάκελος υπάρχει ήδη",
                "Ο φάκελος « {0} » υπάρχει ήδη εδώ. Να προστεθούν τα αρχεία ή να δημιουργηθεί νέος φάκελος;",
                "Προσθήκη σε αυτόν τον φάκελο",
                "Δημιουργία φακέλου « {0} »",
                "Άκυρο",
                "Αυτό το όνομα χρησιμοποιείται ήδη",
                "Υπάρχει ήδη αρχείο με το όνομα « {0} ». Ένας φάκελος δεν μπορεί να έχει το ίδιο όνομα. Να δημιουργηθεί ο φάκελος « {1} »;",
                "Το αρχείο υπάρχει ήδη",
                "Το « {0} » υπάρχει ήδη στον φάκελο προορισμού.",
                "Αντικατάσταση",
                "Διατήρηση και των δύο",
                "Παράλειψη",
                "Εφαρμογή σε όλα τα αρχεία",
                "Η μετακίνηση ολοκληρώθηκε",
                "Μετακινήθηκαν {0} αρχεία στον φάκελο « {1} ».",
                "Μετακινήθηκαν {0} αρχεία στον φάκελο « {1} ». {2} αρχεία δεν μετακινήθηκαν.",
                "Δεν μετακινήθηκε κανένα αρχείο.",
                "Αρχεία που δεν μετακινήθηκαν:",
                "Folderize",
                "Προσθέτει μια εντολή στο μενού δεξιού κλικ των αρχείων. Η εντολή χρησιμοποιεί το όνομα του αρχείου στο οποίο κάνετε δεξί κλικ, χωρίς την επέκταση. Δημιουργείται ένας φάκελος με αυτό το όνομα στο ίδιο σημείο και τα επιλεγμένα αρχεία μετακινούνται μέσα του. Δεν μένουν στην αρχική θέση. Αν ο φάκελος υπάρχει ήδη, μπορείτε να προσθέσετε τα αρχεία ή να δημιουργήσετε νέο φάκελο με όνομα « όνομα (1) ».",
                "Γλώσσα",
                "Αυτόματα (γλώσσα των Windows)",
                "Εγκατάσταση",
                "Απεγκατάσταση",
                "Η εντολή εγκαταστάθηκε.\nΚάντε δεξί κλικ σε ένα αρχείο για να τη δείτε.\nΑν δεν εμφανιστεί, κλείστε την Εξερεύνηση αρχείων και ανοίξτε την ξανά.",
                "Η εντολή αφαιρέθηκε από το μενού.",
                "Να αφαιρεθεί αυτή η εντολή από το μενού;",
                "Δεν ήταν δυνατή η μετακίνηση",
                "Κλείσιμο",
                "Επιλέξτε τη γλώσσα των επιλογών του Folderize στο μενού."
            });

            Add("ja", new string[]
            {
                "「{0}」フォルダーに移動",
                "ここにこのフォルダーを作り、選んだファイルを中へ移動します。",
                "フォルダーは既にあります",
                "フォルダー「{0}」は既にここにあります。ファイルを追加しますか、それとも新しいフォルダーを作りますか?",
                "このフォルダーに追加",
                "フォルダー「{0}」を作成",
                "キャンセル",
                "この名前は使われています",
                "「{0}」というファイルが既にあります。フォルダーに同じ名前は付けられません。フォルダー「{1}」を作成しますか?",
                "ファイルは既にあります",
                "「{0}」は移動先フォルダーに既にあります。",
                "置き換える",
                "両方残す",
                "スキップ",
                "すべてのファイルに適用",
                "移動が完了しました",
                "{0} 個のファイルを「{1}」に移動しました。",
                "{0} 個のファイルを「{1}」に移動しました。{2} 個は移動できませんでした。",
                "移動したファイルはありません。",
                "移動できなかったファイル:",
                "Folderize",
                "ファイルの右クリックメニューにコマンドを追加します。コマンド名は、右クリックしたファイルの名前から拡張子を除いたものです。同じ場所にその名前のフォルダーを作り、選んだファイルを中へ移動します。元の場所には残りません。フォルダーが既にある場合は、ファイルを追加するか、「名前 (1)」という新しいフォルダーを作れます。",
                "言語",
                "自動 (Windows の言語)",
                "インストール",
                "アンインストール",
                "コマンドをインストールしました。\nファイルを右クリックすると表示されます。\n表示されないときは、エクスプローラーを閉じて開き直してください。",
                "コマンドを右クリックメニューから削除しました。",
                "このコマンドを右クリックメニューから削除しますか?",
                "ファイルを移動できませんでした",
                "閉じる",
                "右クリックメニューに表示する Folderize の言語を選んでください。"
            });

            Add("ko", new string[]
            {
                "\"{0}\" 폴더로 이동",
                "여기에 이 폴더를 만들고 선택한 파일을 그 안으로 이동합니다.",
                "폴더가 이미 있습니다",
                "\"{0}\" 폴더가 이미 여기에 있습니다. 파일을 추가할까요, 아니면 새 폴더를 만들까요?",
                "이 폴더에 추가",
                "\"{0}\" 폴더 만들기",
                "취소",
                "이 이름은 이미 사용 중입니다",
                "\"{0}\" 파일이 이미 있습니다. 폴더에 같은 이름을 쓸 수 없습니다. \"{1}\" 폴더를 만들까요?",
                "파일이 이미 있습니다",
                "\"{0}\" 파일이 대상 폴더에 이미 있습니다.",
                "바꾸기",
                "둘 다 유지",
                "건너뛰기",
                "모든 파일에 적용",
                "이동을 마쳤습니다",
                "파일 {0}개를 \"{1}\"(으)로 이동했습니다.",
                "파일 {0}개를 \"{1}\"(으)로 이동했습니다. {2}개는 이동하지 못했습니다.",
                "이동한 파일이 없습니다.",
                "이동하지 못한 파일:",
                "Folderize",
                "파일 오른쪽 클릭 메뉴에 명령을 추가합니다. 명령 이름은 오른쪽 클릭한 파일 이름에서 확장자를 뺀 것입니다. 같은 위치에 그 이름의 폴더를 만들고 선택한 파일을 그 안으로 이동합니다. 원래 위치에는 남지 않습니다. 폴더가 이미 있으면 파일을 추가하거나 \"이름 (1)\" 폴더를 새로 만들 수 있습니다.",
                "언어",
                "자동 (Windows 언어)",
                "설치",
                "제거",
                "명령을 설치했습니다.\n파일을 오른쪽 클릭하면 보입니다.\n보이지 않으면 파일 탐색기를 닫았다가 다시 여세요.",
                "명령을 오른쪽 클릭 메뉴에서 제거했습니다.",
                "이 명령을 오른쪽 클릭 메뉴에서 제거할까요?",
                "파일을 이동하지 못했습니다",
                "닫기",
                "오른쪽 클릭 메뉴에 표시할 Folderize 언어를 선택하세요."
            });

            Add("zh", new string[]
            {
                "移动到文件夹“{0}”",
                "在此处创建此文件夹，并把所选文件移入其中。",
                "文件夹已存在",
                "文件夹“{0}”已在此处。要把文件添加到其中，还是新建一个文件夹？",
                "添加到此文件夹",
                "创建文件夹“{0}”",
                "取消",
                "此名称已被使用",
                "已有名为“{0}”的文件。文件夹不能使用相同的名称。要创建文件夹“{1}”吗？",
                "文件已存在",
                "“{0}”已在目标文件夹中。",
                "替换",
                "保留两者",
                "跳过",
                "应用于所有文件",
                "移动完成",
                "已将 {0} 个文件移动到“{1}”。",
                "已将 {0} 个文件移动到“{1}”。有 {2} 个文件未能移动。",
                "没有文件被移动。",
                "未能移动的文件：",
                "Folderize",
                "在文件的右键菜单中添加一个命令。命令名称使用你右键单击的文件名，不含扩展名。会在同一位置创建同名文件夹，并把所选文件移入其中。文件不会留在原处。如果该文件夹已存在，可以把文件添加进去，或新建一个名为“名称 (1)”的文件夹。",
                "语言",
                "自动（Windows 语言）",
                "安装",
                "卸载",
                "命令已安装。\n右键单击文件即可看到。\n如果没有出现，请关闭文件资源管理器后重新打开。",
                "已从右键菜单中移除该命令。",
                "要从右键菜单中移除该命令吗？",
                "无法移动文件",
                "关闭",
                "选择 Folderize 在右键菜单中的显示语言。"
            });

            Add("zh-TW", new string[]
            {
                "移至資料夾「{0}」",
                "在這裡建立此資料夾，並把選取的檔案移入其中。",
                "資料夾已存在",
                "資料夾「{0}」已在這裡。要將檔案加入其中，還是建立新資料夾？",
                "加入此資料夾",
                "建立資料夾「{0}」",
                "取消",
                "此名稱已被使用",
                "已有名為「{0}」的檔案。資料夾不能使用相同的名稱。要建立資料夾「{1}」嗎？",
                "檔案已存在",
                "「{0}」已在目的資料夾中。",
                "取代",
                "保留兩者",
                "略過",
                "套用至所有檔案",
                "移動完成",
                "已將 {0} 個檔案移至「{1}」。",
                "已將 {0} 個檔案移至「{1}」。有 {2} 個檔案無法移動。",
                "沒有檔案被移動。",
                "未能移動的檔案：",
                "Folderize",
                "在檔案的右鍵功能表中加入命令。命令名稱使用你按右鍵的檔案名稱，不含副檔名。會在同一位置建立同名資料夾，並把選取的檔案移入其中。檔案不會留在原處。如果該資料夾已存在，可以加入檔案，或新建一個名為「名稱 (1)」的資料夾。",
                "語言",
                "自動（Windows 語言）",
                "安裝",
                "解除安裝",
                "命令已安裝。\n在檔案上按右鍵即可看到。\n如果沒有出現，請關閉檔案總管後再開啟。",
                "已從右鍵功能表移除該命令。",
                "要從右鍵功能表移除此命令嗎？",
                "無法移動檔案",
                "關閉",
                "選擇 Folderize 在右鍵功能表中的顯示語言。"
            });

            Add("ar", new string[]
            {
                "نقل إلى المجلد \"{0}\"",
                "ينشئ هذا المجلد هنا وينقل الملفات المحددة إليه.",
                "المجلد موجود بالفعل",
                "المجلد \"{0}\" موجود هنا بالفعل. هل تريد إضافة الملفات إليه أم إنشاء مجلد جديد؟",
                "إضافة إلى هذا المجلد",
                "إنشاء المجلد \"{0}\"",
                "إلغاء",
                "هذا الاسم مستخدم بالفعل",
                "يوجد ملف باسم \"{0}\" بالفعل. لا يمكن لمجلد أن يحمل الاسم نفسه. هل تريد إنشاء المجلد \"{1}\"؟",
                "الملف موجود بالفعل",
                "\"{0}\" موجود بالفعل في مجلد الوجهة.",
                "استبدال",
                "الإبقاء على الاثنين",
                "تخطي",
                "تطبيق على كل الملفات",
                "اكتمل النقل",
                "تم نقل {0} ملف إلى \"{1}\".",
                "تم نقل {0} ملف إلى \"{1}\". تعذر نقل {2} ملف.",
                "لم يُنقل أي ملف.",
                "ملفات لم تُنقل:",
                "Folderize",
                "يضيف أمرًا إلى قائمة النقر بزر الماوس الأيمن للملفات. يستخدم الأمر اسم الملف الذي تنقر عليه بزر الماوس الأيمن، من دون الامتداد. يُنشأ مجلد بهذا الاسم في المكان نفسه، وتُنقل الملفات المحددة إليه. لا تبقى في مكانها الأصلي. إذا كان المجلد موجودًا، يمكنك إضافة الملفات إليه أو إنشاء مجلد جديد باسم \"الاسم (1)\".",
                "اللغة",
                "تلقائي (لغة Windows)",
                "تثبيت",
                "إلغاء التثبيت",
                "تم تثبيت الأمر.\nانقر بزر الماوس الأيمن على ملف لرؤيته.\nإذا لم يظهر، أغلق مستكشف الملفات ثم افتحه من جديد.",
                "تمت إزالة الأمر من القائمة.",
                "هل تريد إزالة هذا الأمر من القائمة؟",
                "تعذر نقل الملفات",
                "إغلاق",
                "اختر لغة خيارات Folderize في القائمة السياقية."
            });
        }
    }
}
