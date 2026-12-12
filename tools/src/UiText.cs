using System;
using System.Globalization;

namespace UsbAudio
{
    enum Phrase
    {
        AppTitle, Options, Update, AutoOpen, HomeTitle, HomeHint, LinkLabel, Paste, Preview, NameLabel,
        Save, ChangeLink, Music,
        EmptyMusic, MusicError, Language, Details, Ready, EmptyClipboard, ClipboardError, InvalidLink,
        LoadingPreview, LoadingHint, PreviewError, Duplicate, NoThumbnail, ReadyToSave, InvalidName,
        Saving, SavingHint, SaveError,
        NameTaken, Saved, ConfirmAutoOn, ConfirmAutoOff, AutoChanging, AutoError, AutoDisabled, AutoEnabled,
        ReturningHome, Updating, UpdateError, Updated, WaitToClose, WatchError, Yes, No, AppUpdate, AppUpdateChecking,
        AppUpToDate, ConfirmAppUpdate, AppUpdateDownloading, AppUpdateError
    }

    static class UiText
    {
        public static string Get(Phrase phrase, bool english, params object[] args)
        {
            string text;
            switch (phrase)
            {
                case Phrase.AppTitle: text = "Yt Usb"; break;
                case Phrase.Options: text = english ? "Options" : "Настройки"; break;
                case Phrase.Update: text = english ? "Update downloader" : "Обновяване на инструмента за изтегляне"; break;
                case Phrase.AutoOpen: text = english ? "Auto-open on this PC" : "Автоотваряне на този компютър"; break;
                case Phrase.HomeTitle: text = english ? "Ready for your next song?" : "Готови ли сте за следващата песен?"; break;
                case Phrase.HomeHint: text = english ? "Paste a YouTube link below to preview it before saving." : "Поставете връзка към YouTube, за да прегледате видеото преди запазване."; break;
                case Phrase.LinkLabel: text = english ? "1. YouTube video link" : "1. Връзка към видео в YouTube"; break;
                case Phrase.Paste: text = english ? "Paste link" : "Постави връзка"; break;
                case Phrase.Preview: text = english ? "Video preview" : "Преглед на видеото"; break;
                case Phrase.NameLabel: text = english ? "2. MP3 filename (you can change it)" : "2. Име на MP3 файла (може да го промените)"; break;
                case Phrase.Save: text = english ? "Save to USB drive" : "Запази на USB флашката"; break;
                case Phrase.ChangeLink: text = english ? "Change link" : "Смяна на връзката"; break;
                case Phrase.Music: text = english ? "MP3s on this USB drive" : "MP3 файлове на USB флашката"; break;
                case Phrase.EmptyMusic: text = english ? "No MP3 files yet." : "Все още няма MP3 файлове."; break;
                case Phrase.MusicError: text = english ? "Could not read the Music folder." : "Папката Music не може да се прочете."; break;
                case Phrase.Language: text = english ? "Switch to Bulgarian" : "Превключване на английски"; break;
                case Phrase.Details: text = english ? "Show details" : "Покажи подробности"; break;
                case Phrase.Ready: text = english ? "Ready when you are." : "Готово за начало."; break;
                case Phrase.EmptyClipboard: text = english ? "There is no link to paste. In YouTube, choose Share, then Copy." : "Няма копирана връзка. В YouTube изберете „Споделяне“, после „Копиране“."; break;
                case Phrase.ClipboardError: text = english ? "Could not read the clipboard. Try pasting the link into the box." : "Копираното не може да се прочете. Поставете връзката направо в полето."; break;
                case Phrase.InvalidLink: text = english ? "Paste a link to one YouTube video or Short, not a playlist or channel." : "Поставете връзка към едно видео или Short, не към плейлист или канал."; break;
                case Phrase.LoadingPreview: text = english ? "Loading the video preview..." : "Зареждане на прегледа..."; break;
                case Phrase.LoadingHint: text = english ? "This may take a few moments." : "Това може да отнеме няколко секунди."; break;
                case Phrase.PreviewError: text = english ? "Could not preview this video. Check the link and your internet connection." : "Прегледът не се зареди. Проверете връзката към видеото и достъпа до интернет."; break;
                case Phrase.Duplicate: text = english ? "Already on this USB drive: {0}" : "Вече е на USB флашката: {0}"; break;
                case Phrase.NoThumbnail: text = english ? "Thumbnail unavailable. You can still save the audio." : "Няма изображение за преглед. Можете да запазите аудиото."; break;
                case Phrase.ReadyToSave: text = english ? "Ready to save." : "Готово за запазване."; break;
                case Phrase.InvalidName: text = english ? "Choose a filename of 1 to 100 characters without symbols like /, : or ?." : "Въведете име от 1 до 100 знака без символи като /, : или ?."; break;
                case Phrase.Saving: text = english ? "Downloading and converting to MP3..." : "Изтегляне и преобразуване в MP3..."; break;
                case Phrase.SaveError: text = english ? "Could not save the MP3. Check the drive and your internet connection." : "MP3 файлът не се запази. Проверете флашката и достъпа до интернет."; break;
                case Phrase.NameTaken: text = english ? "That filename is already in Music. Choose another filename." : "В папката Music вече има файл с това име. Изберете друго име."; break;
                case Phrase.Saved: text = english ? "Saved successfully to the USB drive: {0}" : "Успешно запазено на USB флашката: {0}"; break;
                case Phrase.ConfirmAutoOn: text = english
                        ? "Open Yt Usb when this USB drive is connected on this Windows account?\r\n\r\nA helper will start with Windows. It won't download anything automatically. Use the same checkbox to turn it off."
                        : "Да се отваря ли Yt Usb, когато включите тази USB флашка в този профил на Windows?\r\n\r\nС Windows ще се стартира помощна програма. Тя няма да изтегля нищо автоматично. За да я изключите, махнете отметката.";
                    break;
                case Phrase.ConfirmAutoOff: text = english ? "Stop opening this app automatically on this Windows account?" : "Да се изключи ли автоматичното отваряне за този профил на Windows?"; break;
                case Phrase.AutoChanging: text = english ? "Changing auto-open..." : "Промяна на автоматичното отваряне..."; break;
                case Phrase.AutoError: text = english ? "Could not change auto-open. You can still open the app from the USB drive." : "Автоматичното отваряне не можа да се промени. Можете да отворите приложението от USB флашката."; break;
                case Phrase.AutoDisabled: text = english ? "Auto-open is off on this Windows account." : "Автоматичното отваряне е изключено за този профил на Windows."; break;
                case Phrase.AutoEnabled: text = english ? "Auto-open is on. The app will open the next time this USB drive is connected." : "Автоматичното отваряне е включено. Приложението ще се отвори следващия път, когато включите USB флашката."; break;
                case Phrase.Updating: text = english ? "Updating the downloader..." : "Обновяване на инструмента за изтегляне..."; break;
                case Phrase.UpdateError: text = english ? "Could not update the downloader." : "Инструментът за изтегляне не можа да се обнови."; break;
                case Phrase.Updated: text = english ? "The downloader is up to date." : "Инструментът за изтегляне е обновен."; break;
                case Phrase.WaitToClose: text = english ? "Please wait for the current step to finish before closing the app." : "Изчакайте текущата стъпка да приключи, преди да затворите приложението."; break;
                case Phrase.WatchError: text = english ? "Auto-open could not start the app. You can still open it from the USB drive." : "Приложението не се отвори автоматично. Можете да го отворите от USB флашката."; break;
                case Phrase.SavingHint: text = english ? "This may take a moment. Keep the USB drive connected." : "Това може да отнеме малко време. Не изваждайте USB флашката."; break;
                case Phrase.ReturningHome: text = english ? "Returning to your music..." : "Връщане към музиката..."; break;
                case Phrase.Yes: text = english ? "Yes" : "Да"; break;
                case Phrase.No: text = english ? "No" : "Не"; break;
                case Phrase.AppUpdate: text = english ? "Update" : "Обнови"; break;
                case Phrase.AppUpdateChecking: text = english ? "Checking GitHub for an app update..." : "Проверка за нова версия в GitHub..."; break;
                case Phrase.AppUpToDate: text = english ? "The app is up to date (version {0})." : "Приложението е с най-новата версия ({0})."; break;
                case Phrase.ConfirmAppUpdate: text = english ? "Install version {0}? The app will close and reopen. Your MP3 files and media tools will not change." : "Да се инсталира ли версия {0}? Приложението ще се затвори и отвори отново. MP3 файловете и инструментите няма да се променят."; break;
                case Phrase.AppUpdateDownloading: text = english ? "Downloading version {0}. Keep the USB drive connected." : "Изтегляне на версия {0}. Не изваждайте USB флашката."; break;
                case Phrase.AppUpdateError: text = english ? "Could not update the app. Check your internet connection and that the GitHub release is public." : "Приложението не можа да се обнови. Проверете достъпа до интернет и дали версията в GitHub е публична."; break;
                default: throw new ArgumentOutOfRangeException("phrase");
            }
            return string.Format(CultureInfo.CurrentCulture, text, args);
        }
    }
}
