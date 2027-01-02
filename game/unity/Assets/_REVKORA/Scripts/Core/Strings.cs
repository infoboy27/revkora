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
            ["staging"] = ("Hold Space (brake) and S, press R for the lights. At green: release Space, hold W. E shifts up.\nMouse: click BRAKE, press START and hold THROTTLE at green.",
                "Mantén Espacio (freno) y S, y pulsa R para las luces. En verde: suelta Espacio y mantén W. E sube de marcha.\nRatón: clic en FRENO, pulsa SALIDA y mantén ACELERAR en verde."),
            ["start_lights"] = ("The lights are off: press R or START.", "Las luces están apagadas: pulsa R o SALIDA."),
            ["start_lights_touch"] = ("The lights are off: tap START.", "Las luces están apagadas: toca SALIDA."),
            ["release_brake"] = ("RELEASE THE BRAKE!", "¡SUELTA EL FRENO!"),
            ["accelerate"] = ("ACCELERATE!", "¡ACELERA!"),
            ["tut_over"] = ("Too many revs: hold S instead of W, or press lower on THROTTLE.", "Demasiadas revoluciones: mantén S en vez de W, o pisa ACELERAR más abajo."),
            ["tut_over_touch"] = ("Too many revs: slide your finger down on THROTTLE.", "Demasiadas revoluciones: baja el dedo en ACELERAR."),
            ["ready"] = ("READY {0}", "LISTO {0}"),
            ["go"] = ("GO!", "¡YA!"),
            ["false_start"] = ("FALSE START", "SALIDA EN FALSO"),
            ["finish"] = ("FINISH", "META"),
            ["result"] = ("ET  {0}\nReaction  {1}\nTrap speed  {2:0.0} km/h", "ET  {0}\nReacción  {1}\nVelocidad final  {2:0.0} km/h"),
            ["record"] = ("NEW BEST", "NUEVO RÉCORD"),
            ["reward"] = ("+{0} GC", "+{0} GC"),
            ["staging_touch"] = ("Hold BRAKE and press low on THROTTLE (about 2,500 rpm). At green, release BRAKE and slide up.",
                "Mantén FRENO y pisa ACELERAR por abajo (unas 2,500 rpm). En verde, suelta FRENO y sube el dedo."),
            ["tutorial"] = ("Tutorial", "Tutorial"),
            ["skip"] = ("Skip", "Saltar"),
            ["tut_step"] = ("STEP {0} OF {1}", "PASO {0} DE {1}"),
            ["tut_brake"] = ("Hold the BRAKE: Space key, or click the pedal once.", "Mantén el FRENO: tecla Espacio, o un clic en el pedal."),
            ["tut_brake_touch"] = ("Hold BRAKE with your left thumb.", "Mantén FRENO con el pulgar izquierdo."),
            ["tut_revs"] = ("Without releasing the brake, hold S (or press low on THROTTLE) until the bar stays in the green zone.",
                "Sin soltar el freno, mantén S (o pisa ACELERAR por abajo) hasta que la barra se quede en la zona verde."),
            ["tut_revs_touch"] = ("Without releasing the brake, press low on THROTTLE. Slide until the bar stays in the green zone.",
                "Sin soltar el freno, pisa ACELERAR por abajo. Desliza el dedo hasta que la barra se quede en la zona verde."),
            ["tut_countdown"] = ("Good. Keep holding the brake and wait for the green light.", "Bien. No sueltes el freno y espera la luz verde."),
            ["tut_launch"] = ("GREEN! Release Space and hold W. Mouse: press the top of THROTTLE.", "¡VERDE! Suelta Espacio y mantén W. Ratón: pisa ACELERAR por arriba."),
            ["tut_launch_touch"] = ("GREEN! Release BRAKE and slide up on THROTTLE.", "¡VERDE! Suelta FRENO y sube el dedo en ACELERAR."),
            ["tut_shift"] = ("Keep the throttle down. Near the red line you will shift up.", "Sigue acelerando. Cerca de la línea roja subirás de marcha."),
            ["tut_hold"] = ("Now! Press E to shift up. The car waits for you this time.", "¡Ahora! Pulsa E para subir de marcha. Esta vez el coche te espera."),
            ["tut_hold_touch"] = ("Now! Tap + to shift up. The car waits for you this time.", "¡Ahora! Toca + para subir de marcha. Esta vez el coche te espera."),
            ["tut_drive"] = ("Well done. Shift up on every beep, all the way to the finish.", "Muy bien. Sube de marcha con cada pitido, hasta la meta."),
            ["tut_drive_auto"] = ("Well done. The gearbox shifts by itself: full throttle to the finish.", "Muy bien. La caja cambia sola: acelera a fondo hasta la meta."),
            ["tut_done"] = ("TUTORIAL COMPLETE", "TUTORIAL COMPLETADO"),
            ["tut_result"] = ("Reaction  {0:0.000} s     ET  {1:0.000} s", "Reacción  {0:0.000} s     ET  {1:0.000} s"),
            ["tut_shifts"] = ("Shifts on time  {0} of {1}", "Cambios a tiempo  {0} de {1}"),
            ["tut_tip_None"] = ("Excellent run. You are ready for the rival.", "Excelente carrera. Ya puedes con el rival."),
            ["tut_tip_Reaction"] = ("Tip: watch the lights and release the brake as soon as green appears.", "Consejo: mira las luces y suelta el freno en cuanto salga el verde."),
            ["tut_tip_LowRevs"] = ("Tip: keep the bar in the green zone until you launch.", "Consejo: mantén la barra en la zona verde hasta salir."),
            ["tut_tip_HighRevs"] = ("Tip: launch with fewer revs; the tires spin above the green zone.", "Consejo: sal con menos revoluciones; por encima de la zona verde patinas."),
            ["tut_tip_LateShift"] = ("Tip: shift on the beep, before the engine hits its limit.", "Consejo: cambia con el pitido, antes de que el motor llegue al límite."),
            ["tut_tip_EarlyShift"] = ("Tip: wait for the beep before shifting up.", "Consejo: espera el pitido antes de subir de marcha."),
            ["tut_false"] = ("You accelerated without the brake before green.\nTry again: hold the brake until the green light.", "Aceleraste sin el freno antes del verde.\nPrueba otra vez: mantén el freno hasta la luz verde."),
            ["tut_race"] = ("RACE", "CORRER"),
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
        public static bool Has(string key) => Table.ContainsKey(key);
        public static string Get(string key, params object[] args) => string.Format(Get(key), args);
        public static string Time(double seconds) => seconds > 0 ? seconds.ToString("0.000") + " s" : "--";
        public static IEnumerable<KeyValuePair<string, (string en, string es)>> All => Table;
    }
}
