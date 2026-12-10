namespace PiedrasIncr.Audio
{
    /// <summary>
    /// Nombres de los sonidos de la SoundLibrary (Assets/Audio/Resources/SoundLibrary.asset).
    /// El codigo los pide siempre por aqui: AudioManager.Play(Sonidos.X).
    /// Clip, volumen, 2D/3D y limites de cada uno se ajustan en la SoundLibrary, no en el codigo.
    /// Los que empiezan por PH_ son PLACEHOLDERS (ver abajo): hay que sustituir su clip por el definitivo.
    /// </summary>
    public static class Sonidos
    {
        // ---------- Jugador ----------
        public const string Patada = "Patada";

        // ---------- Intro (Txema Beriain) ----------
        /// <summary>Audio de la animacion de la intro: empieza cuando la nave despega.</summary>
        public const string IntroAnimacion = "Intro_Animacion";
        /// <summary>Frenada grave (Slowdown_Sub). Sin usar: la intro ya lleva su frenada dentro de Intro_Animacion.</summary>
        public const string NaveFrenada = "Nave_Frenada";

        // ---------- Ruletas: puerta de la nave y tapa de la gasolinera (Txema Beriain) ----------
        /// <summary>Mientras se gira una ruleta (Ruleta_Puertanave). En bucle.</summary>
        public const string RuletaGiro = "Ruleta_Giro";
        /// <summary>La ruleta llega al tope (Confirmacion_Finalizacionaperturanave). Las dos ruletas.</summary>
        public const string RuletaTope = "Ruleta_Tope";
        /// <summary>La puerta redonda de la nave se abre (Apertura_Puertanave).</summary>
        public const string PuertaNaveApertura = "PuertaNave_Apertura";
        /// <summary>La tapa del agujero de la gasolinera se abre (Apertura_Tapa_Gasolinera).</summary>
        public const string TapaGasolineraApertura = "TapaGasolinera_Apertura";
        /// <summary>La tapa del agujero termina de abrirse (Fin_Apertura_Tapa_Gasolinera).</summary>
        public const string TapaGasolineraFin = "TapaGasolinera_Fin";

        // ---------- Manguera (Txema Beriain) ----------
        /// <summary>Se agarra o se enchufa la boquilla de la manguera (Coger_Manguera).</summary>
        public const string MangueraCoger = "Manguera_Coger";

        // ---------- Aranas (Txema Beriain) ----------
        /// <summary>Una arana sale del generador (Spiderbot_01).</summary>
        public const string AranaSalida = "Arana_Salida";

        // ---------- SFX de Inigo Herrera (Assets/Audio/SFX/Inigo) ----------
        /// <summary>Aspiradora del fusil de monedas mientras se mantiene la tecla (Suction_Vapor_Loop). En bucle.</summary>
        public const string ArmaAspiradora = "Arma_Aspiradora";
        /// <summary>Ventilador construido girando (Fan). En bucle, 3D.</summary>
        public const string VentiladorBucle = "Ventilador_Bucle";
        /// <summary>Herramienta torbellino activa, clic izquierdo (Wind). En bucle.</summary>
        public const string HerramientaTorbellino = "HerramientaTorbellino";
        /// <summary>La cara de una pantalla LED falla, parpadeo a triste / a sonriente (Electric_Glitch).</summary>
        public const string PantallaLedFallo = "PantallaLed_Fallo";
        /// <summary>El Fisionador se desbloquea, estalla la roca y aparece la maquina (Magic_Poof_Appear).</summary>
        public const string FisionadorDesbloqueo = "Fisionador_Desbloqueo";

        // ======================================================================
        // PLACEHOLDERS: recortados del video "SFX Inigo Herrera 1". Clips en
        // Assets/Audio/SFX/Placeholder. Sustituir el clip en la SoundLibrary, sin tocar codigo.
        // ======================================================================

        /// <summary>PLACEHOLDER. Zumbido de las pantallas LED de la tienda. En bucle, 3D de corto alcance.</summary>
        public const string PH_PantallaLedZumbido = "PH_PantallaLed_Zumbido";
    }
}
