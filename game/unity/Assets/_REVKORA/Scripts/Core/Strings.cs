using System.Collections.Generic;

namespace Revkora.Core
{
    /// <summary>Minimal bilingual string table; replace with Unity Localization when copy is approved (RVK-019).</summary>
    public static class Strings
    {
        public static bool Spanish = true;

        private static readonly Dictionary<string, (string en, string es)> Table = new Dictionary<string, (string, string)>
        {
            ["garage"] = ("GARAGE", "GARAJE"),
            ["race"] = ("PRACTICE RUN", "PRÁCTICA"),
            ["credits"] = ("{0:N0} GC", "{0:N0} GC"),
            ["best"] = ("Best ET  {0}", "Mejor ET  {0}"),
            ["specs"] = ("{0:0} hp   |   {1:0} kg   |   {2} gears   |   FWD", "{0:0} hp   |   {1:0} kg   |   {2} marchas   |   FWD"),
            ["final_drive"] = ("Final drive  {0:0.00}", "Relación final  {0:0.00}"),
            ["tire_buy"] = ("Sport tires  {0} GC", "Neumáticos sport  {0} GC"),
            ["tire_stock"] = ("Tires: street", "Neumáticos: calle"),
            ["tire_sport"] = ("Tires: sport", "Neumáticos: sport"),
            ["auto"] = ("Shifting: automatic", "Cambio: automático"),
            ["manual"] = ("Shifting: manual", "Cambio: manual"),
            ["language"] = ("Español", "English"),
            ["start"] = ("START", "SALIDA"),
            ["restart"] = ("RUN AGAIN", "REPETIR"),
            ["back"] = ("GARAGE", "GARAJE"),
            ["staging"] = ("Hold BRAKE and about 2,500 rpm (S key or low on the pedal), then W at green.  Space brake, E/Q shift", "Mantén FRENO y unas 2,500 rpm (tecla S o pedal abajo); en verde, W.  Espacio frena, E/Q marchas"),
            ["ready"] = ("READY {0}", "LISTO {0}"),
            ["go"] = ("GO!", "¡YA!"),
            ["false_start"] = ("FALSE START", "SALIDA EN FALSO"),
            ["finish"] = ("FINISH", "META"),
            ["result"] = ("ET  {0}\nReaction  {1}\nTrap speed  {2:0.0} km/h", "ET  {0}\nReacción  {1}\nVelocidad final  {2:0.0} km/h"),
            ["record"] = ("NEW BEST", "NUEVO RÉCORD"),
            ["reward"] = ("+{0} GC", "+{0} GC"),
            ["staging_touch"] = ("Hold BRAKE and press low on THROTTLE (about 2,500 rpm). At green, release BRAKE and slide up.",
                "Mantén FRENO y pisa ACELERAR por abajo (unas 2,500 rpm). En verde, suelta FRENO y sube el dedo."),
            ["win"] = ("YOU WIN", "GANASTE"),
            ["lose"] = ("RIVAL WINS", "GANA EL RIVAL"),
            ["rival"] = ("Rival  {0}  (reaction {1})", "Rival  {0}  (reacción {1})"),
            ["paused"] = ("PAUSED", "PAUSA"),
            ["resume"] = ("CONTINUE", "CONTINUAR"),
            ["volume"] = ("Sound: {0}%", "Sonido: {0}%"),
            ["throttle"] = ("THROTTLE", "ACELERAR"),
            ["brake"] = ("BRAKE", "FRENO"),
            ["spin"] = ("WHEELSPIN", "PATINA"),
        };

        public static string Get(string key) => Table.TryGetValue(key, out var v) ? (Spanish ? v.es : v.en) : key;
        public static string Get(string key, params object[] args) => string.Format(Get(key), args);
        public static string Time(double seconds) => seconds > 0 ? seconds.ToString("0.000") + " s" : "--";
        public static IEnumerable<KeyValuePair<string, (string en, string es)>> All => Table;
    }
}
