using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Controlador principal del carruaje (Caballos + Carroza).
/// Controla la aceleración arcade por etapas (Espacio), frenado (S), derrape (Shift),
/// adaptación continua a desniveles y pendientes del terreno (gradiente),
/// prevención de volcamientos, detección de caídas a zanjas/abismos con retorno a la
/// última posición segura y efecto de 3 parpadeos por daño.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CrazyCarriageController : MonoBehaviour
{
    public enum MovementStage { Detenido, Lento, Medio, GalopeRapido }

    // =========================================================================
    // 1. REFERENCIAS DEL CARRUAJE
    // =========================================================================

    [Header("Referencias del Carruaje (Auto-detectadas)")]
    [Tooltip("Punto de enganche donde la carroza se conecta a los caballos")]
    public Transform hitchPoint;

    [Tooltip("Objeto visual de la carroza (si se deja vacío, busca 'Carroza' en la jerarquía)")]
    public Transform carrozaTransform;

    [Tooltip("Distancia que mantiene la carroza detrás del punto de enganche")]
    public float hitchDistance = 2.8f;

    [Tooltip("Velocidad con la que la carroza sigue el giro de los caballos")]
    public float carriageFollowSpeed = 6.0f;

    // =========================================================================
    // 2. PROGRESION Y VELOCIDADES
    // =========================================================================

    [Header("Progresión y Aceleración (Espacio)")]
    public float inputWindowTime = 1.5f;
    public float maxSprintDuration = 3.0f;
    public int maxSprintUses = 3;
    public int remainingSprintUses;

    [Header("Velocidades y Frenado (Tecla S)")]
    public float slowSpeed = 4f;
    public float mediumSpeed = 10f;
    public float fastSpeed = 19f;
    public float accelerationRate = 13f;
    public float decelerationRate = 8f;
    [Tooltip("Fuerza con la que frena la carroza al mantener presionada la tecla S")]
    public float brakeRate = 13f;

    [Header("Giro Normal (Sin Shift)")]
    public float turnSpeed = 110f;
    [Tooltip("Al ir rápido SIN Shift, cuesta más doblar (te abres en las curvas)")]
    [Range(0.1f, 1f)] public float highSpeedTurnFactor = 0.35f;

    [Header("Derrape (Mantener Shift + Dirección)")]
    [Tooltip("Velocidad mínima para poder derrapar (ej. etapa Medio o Galope Rápido)")]
    public float minSpeedToDrift = 9f;
    [Tooltip("Multiplicador de giro al derrapar con Shift")]
    public float driftTurnMultiplier = 1.85f;
    [Tooltip("Qué tanto patinan los caballos de costado (menor = más resbaladizo)")]
    public float driftTraction = 3.5f;
    [Tooltip("Ángulo extra que se abre la cola de la carroza al derrapar")]
    public float carriageDriftSwingAngle = 38f;
    [Tooltip("Qué tan lento recupera la línea la carroza durante el derrape")]
    public float carriageDriftFollowSpeed = 2.5f;

    // =========================================================================
    // 3. ADAPTACION AL TERRENO Y DESNIVELES (GRADIENTE)
    // =========================================================================

    [Header("Adaptación al Terreno y Desniveles (Gradiente)")]
    [Tooltip("Capas físicas consideradas como suelo / terreno (por defecto Everything)")]
    public LayerMask capaTerreno = ~0;

    [Tooltip("Distancia máxima del raycast hacia abajo para encontrar el suelo")]
    public float distanciaRaycastSuelo = 15.0f;

    [Tooltip("Altura de los caballos respecto al suelo detectado (0 = se auto-calibra al iniciar)")]
    public float alturaCaballosSobreSuelo = 0f;

    [Tooltip("Altura de la carroza respecto al suelo detectado (1.0 = nivelada con los caballos)")]
    public float alturaCarrozaSobreSuelo = 1.0f;

    [Tooltip("Velocidad con la que el carruaje sube o baja verticalmente para copiar el desnivel")]
    public float velocidadAjusteAltura = 14.0f;

    [Tooltip("Velocidad con la que los caballos y la carroza se inclinan según el gradiente (pendiente)")]
    public float velocidadAlineacionPendiente = 9.0f;

    [Tooltip("Ángulo máximo de pendiente en grados que se permite subir o bajar sin perder tracción")]
    public float anguloMaximoPendiente = 50.0f;

    [Tooltip("Distancia hacia adelante (en metros) para anticipar rampas y pendientes antes del impacto frontal")]
    public float distanciaAnticipacionFrontal = 1.8f;

    // =========================================================================
    // 4. PREVENCION DE VOLCAMIENTO Y RESCATE DE ZANJAS (RESPAWN Y PARPADEO)
    // =========================================================================

    [Header("Prevención de Volcamiento y Rescate de Zanjas")]
    [Tooltip("Si está activo, el sistema auto-endereza el vehículo para que sea imposible voltearse en conducción normal")]
    public bool autoEnderezar = true;

    [Tooltip("Altura Y mínima en el mapa: si caes a una zanja o abismo por debajo de este valor, se activa el rescate")]
    public float alturaCaidaZanja = -50.0f;

    [Tooltip("Tiempo máximo en segundos que el carruaje puede estar en el aire sin tocar suelo antes de activar el rescate")]
    public float tiempoMaximoEnAire = 2.0f;

    [Tooltip("Intervalo en segundos para registrar un punto seguro sobre el camino")]
    public float intervaloGuardadoPosicionSegura = 1.2f;

    [Tooltip("Cantidad de veces que parpadean los caballos y la carroza al recibir daño por caída o vuelco")]
    public int cantidadParpadeosDano = 3;

    [Tooltip("Duración de cada fase de parpadeo (segundos apagado / segundos encendido)")]
    public float duracionParpadeo = 0.15f;

    // =========================================================================
    // 5. ESTADO ACTUAL (LECTURA)
    // =========================================================================

    [Header("Estado Actual (Lectura)")]
    public MovementStage currentStage = MovementStage.Detenido;
    public float currentSpeed;
    public bool isDrifting;
    public bool isBraking;
    public int spacePressCount;

    [Header("Truco Desarrollador (Tecla J)")]
    [Tooltip("Activa o desactiva (con la tecla J) andar a máxima velocidad sin límites de tiempo ni usos")]
    public bool trucoVelocidadMaximaInfinita = false;

    [Tooltip("Velocidad opcional para el truco (0 = usa 'fastSpeed', la máxima velocidad normal del carruaje)")]
    public float velocidadTrucoDesarrollador = 0f;

    [Tooltip("Indica si el vehículo está tocando el suelo")]
    public bool enContactoConSuelo = true;

    [Tooltip("Indica si actualmente se está ejecutando el efecto de respawn y parpadeo")]
    public bool estaRespawnando = false;

    // Variables internas de control
    private Rigidbody rb;
    private float targetMaxSpeed;
    private float lastInputTime;
    private float sprintTimer;
    private float turnInput;
    private bool shiftHeld;

    private Vector3 localForwardAxis = Vector3.forward;
    private Vector3 currentMoveDirection;
    private Quaternion currentCarriageRot;
    private Quaternion carriageRotationOffset = Quaternion.identity;
    private float offsetRealCaballosY = 0f;
    private float offsetRealCarrozaY = 0f;
    private float currentYaw = 0f;

    // Variables de rescate y última posición segura
    private Vector3 ultimaPosicionSeguraCaballos;
    private Quaternion ultimaRotacionSeguraCaballos;
    private Vector3 ultimaPosicionSeguraCarroza;
    private Quaternion ultimaRotacionSeguraCarroza;
    private float timerGuardadoSeguro = 0f;
    private float timerEnAire = 0f;
    private float timerVolcado = 0f;
    private float slowSpeedBase = 4f;
    private float mediumSpeedBase = 10f;
    private float fastSpeedBase = 19f;
    private float multiplicadorVelocidadLunar = 1f;
    private Coroutine corrutinaParpadeoActual = null;

    // =========================================================================
    // INICIALIZACION
    // =========================================================================

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        // Congelamos rotaciones físicas directas en el Rigidbody para que nunca
        // vuelque por un choque físico, controlando la rotación de forma suave y precisa
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        // Auto-protección: Si Unity deserializó valores en 0 desde escenas existentes
        VerificarValoresPorDefecto();

        slowSpeedBase = slowSpeed;
        mediumSpeedBase = mediumSpeed;
        fastSpeedBase = fastSpeed;

        remainingSprintUses = maxSprintUses;
        AutoFindReferences();
    }

    private void OnValidate()
    {
        VerificarValoresPorDefecto();
    }

    private void VerificarValoresPorDefecto()
    {
        if (capaTerreno.value == 0) capaTerreno = ~0;
        if (distanciaRaycastSuelo <= 0.1f) distanciaRaycastSuelo = 15.0f;
        if (alturaCarrozaSobreSuelo <= 0.01f) alturaCarrozaSobreSuelo = 1.0f;
        if (velocidadAjusteAltura <= 0.1f) velocidadAjusteAltura = 14.0f;
        if (velocidadAlineacionPendiente <= 0.1f) velocidadAlineacionPendiente = 9.0f;
        if (anguloMaximoPendiente <= 1f) anguloMaximoPendiente = 50.0f;
        if (distanciaAnticipacionFrontal <= 0.1f) distanciaAnticipacionFrontal = 1.8f;
        if (alturaCaidaZanja > -10f) alturaCaidaZanja = -50.0f;
        if (tiempoMaximoEnAire <= 0.1f) tiempoMaximoEnAire = 2.0f;
        if (intervaloGuardadoPosicionSegura <= 0.1f) intervaloGuardadoPosicionSegura = 1.2f;
        if (cantidadParpadeosDano <= 0) cantidadParpadeosDano = 3;
        if (duracionParpadeo <= 0.01f) duracionParpadeo = 0.15f;
    }

    private void AutoFindReferences()
    {
        if (hitchPoint == null)
        {
            Transform foundHitch = transform.Find("Hitchpoint");
            hitchPoint = (foundHitch != null) ? foundHitch : transform;
        }

        if (carrozaTransform == null)
        {
            GameObject foundCarroza = GameObject.Find("Carroza");
            if (foundCarroza != null) carrozaTransform = foundCarroza.transform;
        }
    }

    void Start()
    {
        AutoFindReferences();
        DesactivarColisionesEntreCaballosYCarroza();
        ConfigurarCollidersParaSubirPendientes();
        SetStage(MovementStage.Detenido);

        currentYaw = transform.eulerAngles.y;

        CalibrarAlturasInicialesSobreSuelo();

        if (carrozaTransform != null)
        {
            // Garantizar que la carroza tenga Rigidbody Kinemático para que PhysX
            // no la trate como un collider estático penetrando el suelo
            Rigidbody carrozaRb = carrozaTransform.GetComponent<Rigidbody>();
            if (carrozaRb == null)
            {
                carrozaRb = carrozaTransform.gameObject.AddComponent<Rigidbody>();
            }
            carrozaRb.isKinematic = true;
            carrozaRb.useGravity = false;
            carrozaRb.interpolation = RigidbodyInterpolation.Interpolate;

            Vector3 toCarriage = carrozaTransform.position - transform.position;
            toCarriage.y = 0f;

            if (toCarriage.magnitude > 0.1f)
            {
                hitchDistance = toCarriage.magnitude;
                Vector3 worldForward = -toCarriage.normalized;
                localForwardAxis = transform.InverseTransformDirection(worldForward);
            }

            Vector3 forwardWorld = GetWorldForward();
            currentMoveDirection = forwardWorld;

            Quaternion lookRot = Quaternion.LookRotation(forwardWorld, Vector3.up);
            carriageRotationOffset = Quaternion.Inverse(lookRot) * carrozaTransform.rotation;

            if (hitchPoint != transform && hitchPoint.localPosition.sqrMagnitude < 0.05f)
            {
                hitchPoint.localPosition = -localForwardAxis * 0.6f;
            }

            carrozaTransform.SetParent(null);
            currentCarriageRot = lookRot;
            UpdateCarriageTrailer(true);
        }
        else
        {
            currentMoveDirection = GetWorldForward();
        }

        GuardarPosicionSeguraActual();
    }

    /// <summary>
    /// Desactiva colisiones físicas entre los colliders de los caballos y la carroza
    /// para evitar rebotes físicos, atascos o impulsos anómalos.
    /// </summary>
    private void DesactivarColisionesEntreCaballosYCarroza()
    {
        Collider[] horseColliders = GetComponentsInChildren<Collider>();
        if (carrozaTransform != null)
        {
            Collider[] carriageColliders = carrozaTransform.GetComponentsInChildren<Collider>();
            foreach (var hc in horseColliders)
            {
                foreach (var cc in carriageColliders)
                {
                    if (hc != null && cc != null)
                    {
                        Physics.IgnoreCollision(hc, cc, true);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Ajusta los colliders del vehículo para que no se atasquen en las aristas de las pendientes
    /// y tengan suficiente despeje del suelo (step offset), permitiendo subir rampas suavemente.
    /// </summary>
    private void ConfigurarCollidersParaSubirPendientes()
    {
        // Crear material físico sin fricción para que el chasis deslice sobre rampas y desniveles
        PhysicsMaterial matSinFriccion = new PhysicsMaterial("VehiculoDeslizante")
        {
            dynamicFriction = 0.0f,
            staticFriction = 0.0f,
            bounciness = 0.0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        Collider[] todosLosColliders = GetComponentsInChildren<Collider>();
        foreach (Collider col in todosLosColliders)
        {
            if (col == null || col.isTrigger) continue;
            col.material = matSinFriccion;

            // Si es un BoxCollider (ej: el bloque 'Caballo'), elevamos la base ligeramente
            // para que actúe como un 'step offset' (despeje de suelo) y no choque contra el bordillo/rampa
            if (col is BoxCollider box)
            {
                if (box.center.y - (box.size.y * 0.5f) < 0.15f)
                {
                    box.center = new Vector3(box.center.x, 0.20f, box.center.z);
                    box.size = new Vector3(box.size.x, 0.65f, box.size.z);
                }
            }
        }

        if (carrozaTransform != null)
        {
            Collider[] collidersCarroza = carrozaTransform.GetComponentsInChildren<Collider>();
            foreach (Collider col in collidersCarroza)
            {
                if (col == null || col.isTrigger) continue;
                col.material = matSinFriccion;
            }
        }
    }

    /// <summary>
    /// Configura las alturas exactas de los caballos y de la carroza sobre el suelo.
    /// Garantiza que la carroza y los caballos queden a la misma altura visual y ninguno quede enterrado.
    /// </summary>
    private void CalibrarAlturasInicialesSobreSuelo()
    {
        // 1. Caballos: El objeto raíz va sobre el suelo (offset = 0 por defecto)
        offsetRealCaballosY = (alturaCaballosSobreSuelo > 0.01f) ? alturaCaballosSobreSuelo : 0.0f;

        // 2. Carroza: Su centro visual debe quedar a la misma altura que los caballos (por defecto +1.0m)
        if (carrozaTransform != null)
        {
            if (alturaCarrozaSobreSuelo > 0.01f)
            {
                offsetRealCarrozaY = alturaCarrozaSobreSuelo;
            }
            else
            {
                // Si la escala en Y es 2, el centro del cubo debe estar a +1.0m del suelo para que su base repose sobre la carretera
                float mitadAltura = carrozaTransform.lossyScale.y * 0.5f;
                offsetRealCarrozaY = (mitadAltura > 0.1f) ? mitadAltura : 1.0f;
            }
        }
    }

    public Vector3 GetWorldForward()
    {
        Vector3 fwdLocal = (localForwardAxis.sqrMagnitude > 0.001f) ? localForwardAxis : Vector3.forward;
        Vector3 dir = Quaternion.Euler(0f, currentYaw, 0f) * fwdLocal;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.001f ? dir.normalized : (Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward);
    }

    // =========================================================================
    // ENTRADA DE TECLADO Y TIMERS (UPDATE)
    // =========================================================================

    void Update()
    {
        if (Time.timeScale <= 0.0001f || estaRespawnando) return;

        bool spacePressed = false;
        bool jPressed = false;
        turnInput = 0f;
        shiftHeld = false;
        isBraking = false;

        // Input Clásico
        try
        {
            if (Input.GetKeyDown(KeyCode.Space)) spacePressed = true;
            if (Input.GetKeyDown(KeyCode.J)) jPressed = true;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) shiftHeld = true;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) isBraking = true;
            turnInput = Input.GetAxisRaw("Horizontal");
        }
        catch { }

        // New Input System (Unity 6)
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame) spacePressed = true;
            if (Keyboard.current.jKey.wasPressedThisFrame) jPressed = true;
            if (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed) shiftHeld = true;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) isBraking = true;

            float newTurn = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) newTurn -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) newTurn += 1f;
            if (Mathf.Abs(newTurn) > 0.01f) turnInput = newTurn;
        }
#endif

        if (jPressed)
        {
            AlternarTrucoVelocidadMaxima();
        }

        if (trucoVelocidadMaximaInfinita)
        {
            currentStage = MovementStage.GalopeRapido;
            targetMaxSpeed = (velocidadTrucoDesarrollador > 0.1f) ? velocidadTrucoDesarrollador : fastSpeed;
            lastInputTime = Time.time;
            sprintTimer = 0f;
        }
        else if (spacePressed && !isBraking)
        {
            spacePressCount++;
            lastInputTime = Time.time;
            EvaluateStageProgression();
        }

        HandleTimers();
        VerificarCondicionesDeVuelcoOCaida();
    }

    // =========================================================================
    // FISICA Y MOVIMIENTO EN DESNIVELES (FIXEDUPDATE)
    // =========================================================================

    void FixedUpdate()
    {
        if (estaRespawnando) return;

        HandleMovementAndDrift();
        UpdateCarriageTrailer(false);
    }

    /// <summary>
    /// Maneja la aceleración, giro horizontal, inclinación sobre el gradiente del terreno (pendiente)
    /// y ajuste de velocidad vertical para que suba o baje al mismo gradiente de forma estable.
    /// </summary>
    private void HandleMovementAndDrift()
    {
        // 1. Aceleración / Frenado hacia la velocidad objetivo
        if (isBraking)
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, brakeRate * Time.fixedDeltaTime);
            ApplyBrakingStageSync();
        }
        else
        {
            float accel = (currentSpeed < targetMaxSpeed) ? accelerationRate : decelerationRate;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetMaxSpeed, accel * Time.fixedDeltaTime);
        }

        // 2. Derrape
        isDrifting = shiftHeld && Mathf.Abs(turnInput) > 0.01f && currentSpeed >= minSpeedToDrift;

        // 3. Giro horizontal del carruaje (Yaw)
        if (Mathf.Abs(turnInput) > 0.01f)
        {
            float turnAngle;

            if (isDrifting)
            {
                turnAngle = turnInput * turnSpeed * driftTurnMultiplier * Time.fixedDeltaTime;
            }
            else
            {
                float speedPercent = Mathf.Clamp01(currentSpeed / fastSpeed);
                float turnMod = Mathf.Lerp(1f, highSpeedTurnFactor, speedPercent);
                turnAngle = turnInput * turnSpeed * turnMod * Time.fixedDeltaTime;
            }

            currentYaw += turnAngle;
        }

        // 4. Dirección de avance horizontal deseada
        Vector3 forwardHorizontal = GetWorldForward();

        // Suavizado de la dirección de movimiento (Inercia / Derrape estilo GTA)
        float factorSlerp = isDrifting ? driftTraction : 12f;
        currentMoveDirection = Vector3.Slerp(currentMoveDirection, forwardHorizontal, factorSlerp * Time.fixedDeltaTime).normalized;

        // 5. DETECCION DEL TERRENO Y ADAPTACION AL GRADIENTE (DESNIVEL Y RAMPAS)
        bool haySuelo = ObtenerDatosSuelo(transform.position, out RaycastHit hitSuelo);
        enContactoConSuelo = haySuelo;

        // Anticipación frontal: detectar si el frente del carruaje (caballos) se aproxima a una subida/pendiente
        Vector3 posFrontal = transform.position + (forwardHorizontal * distanciaAnticipacionFrontal);
        bool haySueloFrontal = ObtenerDatosSuelo(posFrontal, out RaycastHit hitFrontal);

        Vector3 normalEfectiva = Vector3.up;

        if (haySuelo)
        {
            timerEnAire = 0f;

            float anguloSuelo = Vector3.Angle(Vector3.up, hitSuelo.normal);
            normalEfectiva = (anguloSuelo <= anguloMaximoPendiente) ? hitSuelo.normal : Vector3.up;

            // Altura deseada directamente sobre el suelo detectado bajo el centro
            float yDeseada = hitSuelo.point.y + offsetRealCaballosY;

            // Si detectamos una subida adelante antes de que el centro llegue a la rampa:
            if (haySueloFrontal && hitFrontal.point.y > hitSuelo.point.y + 0.05f)
            {
                float anguloFrontal = Vector3.Angle(Vector3.up, hitFrontal.normal);
                if (anguloFrontal <= anguloMaximoPendiente)
                {
                    // Mezclamos la normal hacia la de la rampa para empezar a levantar la trompa con antelación
                    normalEfectiva = Vector3.Slerp(normalEfectiva, hitFrontal.normal, 0.65f).normalized;
                }

                // Elevamos la altura objetivo anticipadamente en proporción al desnivel frontal
                float desnivelFrontal = hitFrontal.point.y - hitSuelo.point.y;
                float factorElevacion = Mathf.Clamp01(desnivelFrontal / 1.5f);
                float yAnticipada = Mathf.Lerp(hitSuelo.point.y, hitFrontal.point.y, factorElevacion * 0.5f) + offsetRealCaballosY;
                yDeseada = Mathf.Max(yDeseada, yAnticipada);
            }

            // Suavizado vertical rápido adaptado a la velocidad actual:
            // Aseguramos una velocidad vertical de respuesta alta (mínimo 35 m/s o 2.5x la velocidad de marcha)
            // para que al encarar una cuesta a máxima velocidad nunca se quede rezagado ni se entierre
            float spdVert = Mathf.Max(velocidadAjusteAltura, Mathf.Max(35.0f, currentSpeed * 2.5f));
            float newY = Mathf.MoveTowards(rb.position.y, yDeseada, spdVert * Time.fixedDeltaTime);
            Vector3 posActual = rb.position;
            posActual.y = newY;
            rb.position = posActual;

            // Proyectar el vector de velocidad directamente sobre la pendiente para que el Rigidbody
            // tenga impulso físico ASCENDENTE a lo largo del plano inclinado y no choque horizontalmente contra la rampa
            Vector3 dirMovimientoSobrePendiente = Vector3.ProjectOnPlane(currentMoveDirection, normalEfectiva).normalized;
            if (dirMovimientoSobrePendiente.sqrMagnitude < 0.001f)
            {
                dirMovimientoSobrePendiente = currentMoveDirection;
            }

            rb.linearVelocity = dirMovimientoSobrePendiente * currentSpeed;
        }
        else
        {
            // Solo si no hay suelo debajo (caída libre / zanja)
            timerEnAire += Time.fixedDeltaTime;

            Vector3 posActual = rb.position;
            posActual.y -= 10f * Time.fixedDeltaTime;
            rb.position = posActual;

            rb.linearVelocity = new Vector3(currentMoveDirection.x * currentSpeed * 0.5f, 0f, currentMoveDirection.z * currentSpeed * 0.5f);
        }

        // 6. Orientación de los caballos sobre el gradiente del terreno
        Vector3 dirSobreGradiente = Vector3.ProjectOnPlane(forwardHorizontal, normalEfectiva).normalized;
        if (dirSobreGradiente.sqrMagnitude < 0.001f) dirSobreGradiente = forwardHorizontal;

        Vector3 fwdLocal = (localForwardAxis.sqrMagnitude > 0.001f) ? localForwardAxis : Vector3.forward;
        Quaternion rotacionGradiente = Quaternion.LookRotation(dirSobreGradiente, normalEfectiva);
        Quaternion localOffset = Quaternion.Inverse(Quaternion.LookRotation(fwdLocal, Vector3.up));
        Quaternion rotacionObjetivo = rotacionGradiente * localOffset;

        rb.MoveRotation(Quaternion.Slerp(rb.rotation, rotacionObjetivo, velocidadAlineacionPendiente * Time.fixedDeltaTime));
    }

    /// <summary>
    /// Actualiza la posición y orientación de la carroza remolcada.
    /// Sigue la altura del suelo bajo sus propias ruedas y copia el gradiente de la bajada o subida sin desfasarse.
    /// </summary>
    private void UpdateCarriageTrailer(bool instant)
    {
        if (carrozaTransform == null) return;

        Vector3 horseForward = GetWorldForward();
        Vector3 anchorPos = (hitchPoint != null && hitchPoint != transform)
            ? hitchPoint.position
            : transform.position - (horseForward * 0.5f);

        // 1. Orientación horizontal de arrastre
        Vector3 dirToHitchPlano = new Vector3(anchorPos.x - carrozaTransform.position.x, 0f, anchorPos.z - carrozaTransform.position.z);
        Quaternion horseLookRot = Quaternion.LookRotation(new Vector3(horseForward.x, 0f, horseForward.z).normalized, Vector3.up);

        if (instant)
        {
            currentCarriageRot = horseLookRot;
        }
        else
        {
            Quaternion pullRot = (dirToHitchPlano.sqrMagnitude > 0.001f)
                ? Quaternion.LookRotation(dirToHitchPlano.normalized, Vector3.up)
                : horseLookRot;

            float moveBlend = Mathf.Clamp01(currentSpeed / slowSpeed);
            Quaternion targetRot = Quaternion.Slerp(horseLookRot, pullRot, moveBlend * 0.7f);

            if (isDrifting)
            {
                Quaternion driftSwing = Quaternion.Euler(0f, -turnInput * carriageDriftSwingAngle, 0f);
                targetRot = horseLookRot * driftSwing;
            }

            float followSpd = isDrifting ? carriageDriftFollowSpeed : carriageFollowSpeed;
            currentCarriageRot = Quaternion.Slerp(currentCarriageRot, targetRot, followSpd * Time.fixedDeltaTime);
        }

        // 2. Posición de la carroza detrás del enganche
        float restDistance = (hitchPoint != null && hitchPoint != transform) ? (hitchDistance - 0.5f) : hitchDistance;
        Vector3 posHorizontalDeseada = anchorPos - (currentCarriageRot * Vector3.forward * restDistance);

        // 3. Detección del suelo y gradiente debajo de la carroza
        bool haySueloCarroza = ObtenerDatosSuelo(posHorizontalDeseada, out RaycastHit hitCarroza);

        float newY;
        Vector3 normalCarroza = Vector3.up;

        if (haySueloCarroza)
        {
            float targetCarriageY = hitCarroza.point.y + offsetRealCarrozaY;
            float vertSpeed = Mathf.Max(velocidadAjusteAltura, Mathf.Max(35.0f, currentSpeed * 2.5f));
            newY = instant
                ? targetCarriageY
                : Mathf.MoveTowards(carrozaTransform.position.y, targetCarriageY, vertSpeed * Time.fixedDeltaTime);

            normalCarroza = (Vector3.Angle(Vector3.up, hitCarroza.normal) <= anguloMaximoPendiente) ? hitCarroza.normal : Vector3.up;
        }
        else
        {
            // Si momentáneamente no detecta suelo bajo la carroza, se apoya a la altura del enganche + offset
            float fallbackY = anchorPos.y + offsetRealCarrozaY;
            newY = instant
                ? fallbackY
                : Mathf.MoveTowards(carrozaTransform.position.y, fallbackY, velocidadAjusteAltura * Time.fixedDeltaTime);
        }

        Vector3 posFinalCarroza = new Vector3(posHorizontalDeseada.x, newY, posHorizontalDeseada.z);

        // Inclinación de la carroza según la pendiente del suelo bajo sus ruedas
        Quaternion slopeRotCarroza = Quaternion.FromToRotation(Vector3.up, normalCarroza);
        Quaternion rotacionFinalCarroza = slopeRotCarroza * currentCarriageRot * carriageRotationOffset;

        carrozaTransform.SetPositionAndRotation(posFinalCarroza, rotacionFinalCarroza);
    }

    // =========================================================================
    // UTILIDAD DE RAYCAST PARA DETECCION DE SUELO
    // =========================================================================

    /// <summary>
    /// Lanza un raycast hacia abajo con margen suficiente desde arriba para detectar el suelo
    /// incluso en caídas o desniveles abruptos, ignorando los colliders del propio vehículo.
    /// </summary>
    public bool ObtenerDatosSuelo(Vector3 posicion, out RaycastHit hitSuelo)
    {
        hitSuelo = default;
        // Lanzar desde 5m sobre la posición para tener margen vertical y no comenzar dentro del suelo
        Vector3 origen = new Vector3(posicion.x, posicion.y + 5.0f, posicion.z);
        float distanciaTotal = distanciaRaycastSuelo + 10.0f;

        LayerMask mask = (capaTerreno.value != 0) ? capaTerreno : (LayerMask)(~0);

        RaycastHit[] hits = Physics.RaycastAll(origen, Vector3.down, distanciaTotal, mask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        float menorDistancia = float.MaxValue;
        bool encontrado = false;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (h.collider == null || h.collider.isTrigger) continue;

            // Ignorar al propio caballo y a la carroza
            if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
            if (carrozaTransform != null && (h.transform == carrozaTransform || h.transform.IsChildOf(carrozaTransform))) continue;

            // Ignorar vehículos estacionados (autos, camionetas, camiones, micros) para que nunca se tomen como rampa/suelo
            if (ColisionadorCallesYVeredas.EsVehiculoEnJerarquia(h.transform)) continue;

            // Debe ser una superficie transitable (el vector normal apunta mayormente hacia arriba, no paredes ni techos)
            if (Vector3.Dot(h.normal, Vector3.up) < 0.25f) continue;

            // Descartar cosas que estén muy por encima del vehículo (ej: techos o puentes altos > 3.5m sobre la posición)
            if (h.point.y > posicion.y + 3.5f) continue;

            if (h.distance < menorDistancia)
            {
                menorDistancia = h.distance;
                hitSuelo = h;
                encontrado = true;
            }
        }

        return encontrado;
    }

    // =========================================================================
    // SISTEMA ANTI-VOLCAMIENTO, DETECCION DE ZANJA Y RESPAWN CON PARPADEO
    // =========================================================================

    private void VerificarCondicionesDeVuelcoOCaida()
    {
        if (estaRespawnando) return;

        // 1. CONDICION A: Caída por debajo de la altura mínima de zanja
        if (transform.position.y < alturaCaidaZanja)
        {
            EjecutarRespawnPorCaidaOVolcamiento("Caída a zanja o fuera del mapa");
            return;
        }

        // 2. CONDICION B: Caída libre prolongada en el aire sin tocar suelo
        if (timerEnAire > tiempoMaximoEnAire)
        {
            EjecutarRespawnPorCaidaOVolcamiento("Caída prolongada sin suelo debajo");
            return;
        }

        // 3. CONDICION C: Detección de vuelco físico (inclinado de costado o de cabeza)
        float inclinacionArriba = Vector3.Dot(transform.up, Vector3.up);
        if (inclinacionArriba < 0.25f)
        {
            timerVolcado += Time.deltaTime;
            if (timerVolcado > 0.8f)
            {
                EjecutarRespawnPorCaidaOVolcamiento("Vehículo volcado");
                return;
            }
        }
        else
        {
            timerVolcado = 0f;
        }

        // 4. REGISTRO PERIODICO DE POSICION SEGURA EN EL CAMINO
        timerGuardadoSeguro += Time.deltaTime;
        if (timerGuardadoSeguro >= intervaloGuardadoPosicionSegura)
        {
            timerGuardadoSeguro = 0f;

            if (enContactoConSuelo && inclinacionArriba > 0.80f && timerEnAire <= 0.05f)
            {
                GuardarPosicionSeguraActual();
            }
        }
    }

    private void GuardarPosicionSeguraActual()
    {
        // Solo guardamos si el vehículo está a una altura razonable sobre el suelo
        if (transform.position.y < alturaCaidaZanja + 5f) return;

        ultimaPosicionSeguraCaballos = transform.position;
        ultimaRotacionSeguraCaballos = Quaternion.Euler(0f, currentYaw, 0f);

        if (carrozaTransform != null)
        {
            ultimaPosicionSeguraCarroza = carrozaTransform.position;
            ultimaRotacionSeguraCarroza = Quaternion.Euler(0f, carrozaTransform.eulerAngles.y, 0f);
        }
    }

    [ContextMenu("Forzar Respawn Por Caida")]
    public void EjecutarRespawnPorCaidaOVolcamiento(string razon = "")
    {
        if (estaRespawnando) return;

        Debug.LogWarning($"[CrazyCarriageController] ¡Accidente detectado ({razon})! Reubicando en la última posición segura...");

        currentSpeed = 0f;
        targetMaxSpeed = 0f;
        spacePressCount = 0;
        currentStage = MovementStage.Detenido;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        timerEnAire = 0f;
        timerVolcado = 0f;

        // Teletransportar los caballos a la última posición segura (con un pequeño margen vertical para no incrustarse)
        Vector3 posSeguraCaballos = ultimaPosicionSeguraCaballos;
        posSeguraCaballos.y += 0.2f;

        transform.position = posSeguraCaballos;
        transform.rotation = ultimaRotacionSeguraCaballos;
        rb.position = posSeguraCaballos;
        rb.rotation = ultimaRotacionSeguraCaballos;

        currentYaw = ultimaRotacionSeguraCaballos.eulerAngles.y;
        currentMoveDirection = GetWorldForward();

        // Teletransportar la carroza
        if (carrozaTransform != null)
        {
            Vector3 posSeguraCarroza = (ultimaPosicionSeguraCarroza.sqrMagnitude > 0.01f)
                ? ultimaPosicionSeguraCarroza
                : posSeguraCaballos - (GetWorldForward() * hitchDistance);

            carrozaTransform.position = posSeguraCarroza;
            carrozaTransform.rotation = ultimaRotacionSeguraCarroza;
            UpdateCarriageTrailer(true);
        }

        Physics.SyncTransforms();

        if (corrutinaParpadeoActual != null) StopCoroutine(corrutinaParpadeoActual);
        corrutinaParpadeoActual = StartCoroutine(CorrutinaParpadeoDano());
    }

    /// <summary>
    /// Igual que EjecutarRespawnPorCaidaOVolcamiento, pero además empuja al vehículo
    /// varios metros hacia atrás/adentro para que nunca quede atorado en los límites del mapa.
    /// </summary>
    public void EjecutarRespawnDesdeLimite(Vector3 direccionRetroceso, float distanciaExtra, string razon = "")
    {
        if (estaRespawnando) return;

        Vector3 dirPlana = new Vector3(direccionRetroceso.x, 0f, direccionRetroceso.z);
        if (dirPlana.sqrMagnitude < 0.001f)
        {
            dirPlana = -GetWorldForward();
        }
        dirPlana.Normalize();

        // Retroceder la posición segura guardada para alejarla bien de la pared límite
        Vector3 posRetrocedida = ultimaPosicionSeguraCaballos + (dirPlana * Mathf.Max(0f, distanciaExtra));
        if (ObtenerDatosSuelo(posRetrocedida, out RaycastHit hitSuelo))
        {
            posRetrocedida.y = hitSuelo.point.y + offsetRealCaballosY;
        }

        ultimaPosicionSeguraCaballos = posRetrocedida;

        if (carrozaTransform != null)
        {
            Vector3 forwardSeguro = ultimaRotacionSeguraCaballos * localForwardAxis;
            forwardSeguro.y = 0f;
            if (forwardSeguro.sqrMagnitude < 0.001f) forwardSeguro = -dirPlana;
            ultimaPosicionSeguraCarroza = posRetrocedida - (forwardSeguro.normalized * hitchDistance);
        }

        EjecutarRespawnPorCaidaOVolcamiento(razon);
    }

    /// <summary>
    /// Teletransporta el carruaje (caballos y carroza) a un punto específico del mapa (ej. "Origen"),
    /// deteniendo por completo su velocidad e inercia actual y adaptándolo al nivel del suelo.
    /// </summary>
    public void TeletransportarAPunto(Vector3 posicionDestino, Quaternion rotacionDestino)
    {
        if (corrutinaParpadeoActual != null)
        {
            StopCoroutine(corrutinaParpadeoActual);
            corrutinaParpadeoActual = null;
        }
        estaRespawnando = false;

        currentSpeed = 0f;
        targetMaxSpeed = 0f;
        spacePressCount = 0;
        isDrifting = false;
        SetStage(MovementStage.Detenido);

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        timerEnAire = 0f;
        timerVolcado = 0f;

        Vector3 posCaballos = posicionDestino;
        if (ObtenerDatosSuelo(posCaballos + Vector3.up * 2f, out RaycastHit hitSuelo))
        {
            posCaballos.y = hitSuelo.point.y + offsetRealCaballosY;
        }

        currentYaw = rotacionDestino.eulerAngles.y;
        Quaternion rotCaballos = Quaternion.Euler(0f, currentYaw, 0f);

        transform.position = posCaballos;
        transform.rotation = rotCaballos;

        if (rb != null)
        {
            rb.position = posCaballos;
            rb.rotation = rotCaballos;
        }

        currentMoveDirection = GetWorldForward();

        if (carrozaTransform != null)
        {
            Vector3 posCarroza = posCaballos - (currentMoveDirection * hitchDistance);
            if (ObtenerDatosSuelo(posCarroza + Vector3.up * 2f, out RaycastHit hitCarroza))
            {
                posCarroza.y = hitCarroza.point.y + offsetRealCarrozaY;
            }
            carrozaTransform.position = posCarroza;
            UpdateCarriageTrailer(true);
        }

        Physics.SyncTransforms();
        GuardarPosicionSeguraActual();
    }

    private IEnumerator CorrutinaParpadeoDano()
    {
        estaRespawnando = true;

        List<Renderer> todosLosRenderers = new List<Renderer>();
        todosLosRenderers.AddRange(GetComponentsInChildren<Renderer>());
        if (carrozaTransform != null)
        {
            todosLosRenderers.AddRange(carrozaTransform.GetComponentsInChildren<Renderer>());
        }

        for (int i = 0; i < cantidadParpadeosDano; i++)
        {
            foreach (var r in todosLosRenderers)
            {
                if (r != null) r.enabled = false;
            }
            yield return new WaitForSeconds(duracionParpadeo);

            foreach (var r in todosLosRenderers)
            {
                if (r != null) r.enabled = true;
            }
            yield return new WaitForSeconds(duracionParpadeo);
        }

        foreach (var r in todosLosRenderers)
        {
            if (r != null) r.enabled = true;
        }

        estaRespawnando = false;
        corrutinaParpadeoActual = null;

        Debug.Log("[CrazyCarriageController] Vehículo recuperado y listo para continuar.");
    }

    // =========================================================================
    // PROGRESION DE ETAPAS DE ACELERACION (ESPACIO)
    // =========================================================================

    private void ApplyBrakingStageSync()
    {
        if (currentSpeed <= 0.2f)
        {
            spacePressCount = 0;
            if (currentStage != MovementStage.Detenido) SetStage(MovementStage.Detenido);
        }
        else if (currentSpeed <= slowSpeed)
        {
            spacePressCount = Mathf.Min(spacePressCount, 2);
            if (currentStage != MovementStage.Lento && currentStage != MovementStage.Detenido)
                SetStage(MovementStage.Lento);
        }
        else if (currentSpeed <= mediumSpeed)
        {
            spacePressCount = Mathf.Min(spacePressCount, 6);
            if (currentStage == MovementStage.GalopeRapido)
                SetStage(MovementStage.Medio);
        }
    }

    private void EvaluateStageProgression()
    {
        if (spacePressCount >= 12 && currentStage != MovementStage.GalopeRapido)
        {
            if (remainingSprintUses > 0)
            {
                remainingSprintUses--;
                SetStage(MovementStage.GalopeRapido);
            }
            else
            {
                spacePressCount = 10;
                if (currentStage != MovementStage.Medio) SetStage(MovementStage.Medio);
            }
        }
        else if (spacePressCount >= 5 && currentStage == MovementStage.Lento)
        {
            SetStage(MovementStage.Medio);
        }
        else if (spacePressCount >= 1 && currentStage == MovementStage.Detenido)
        {
            SetStage(MovementStage.Lento);
        }
    }

    private void HandleTimers()
    {
        // Si el truco de desarrollador (Tecla J) está activo, no decae la velocidad ni expira el galope rápido
        if (trucoVelocidadMaximaInfinita) return;

        if (Time.time - lastInputTime > inputWindowTime && currentStage != MovementStage.Detenido)
        {
            spacePressCount = Mathf.Max(0, spacePressCount - 3);

            if (currentStage == MovementStage.GalopeRapido) SetStage(MovementStage.Medio);
            else if (currentStage == MovementStage.Medio && spacePressCount < 5) SetStage(MovementStage.Lento);
            else if (currentStage == MovementStage.Lento && spacePressCount == 0) SetStage(MovementStage.Detenido);

            lastInputTime = Time.time;
        }

        if (currentStage == MovementStage.GalopeRapido)
        {
            sprintTimer += Time.deltaTime;
            if (sprintTimer >= maxSprintDuration)
            {
                spacePressCount = 6;
                SetStage(MovementStage.Medio);
            }
        }
    }

    /// <summary>
    /// Activa o desactiva el truco de desarrollador (Tecla J) para andar a máxima velocidad sin límites.
    /// </summary>
    public void AlternarTrucoVelocidadMaxima()
    {
        trucoVelocidadMaximaInfinita = !trucoVelocidadMaximaInfinita;

        if (trucoVelocidadMaximaInfinita)
        {
            SetStage(MovementStage.GalopeRapido);
            targetMaxSpeed = (velocidadTrucoDesarrollador > 0.1f) ? velocidadTrucoDesarrollador : fastSpeed;
            lastInputTime = Time.time;
            sprintTimer = 0f;
            Debug.Log("[DEV CHEAT] Velocidad máxima sin límites ACTIVADA (Tecla J). Presiona J de nuevo para desactivar.");
        }
        else
        {
            spacePressCount = 0;
            SetStage(MovementStage.Detenido);
            Debug.Log("[DEV CHEAT] Velocidad máxima sin límites DESACTIVADA (Tecla J).");
        }
    }

    private void SetStage(MovementStage newStage)
    {
        currentStage = newStage;
        sprintTimer = 0f;

        switch (currentStage)
        {
            case MovementStage.Detenido: targetMaxSpeed = 0f; break;
            case MovementStage.Lento: targetMaxSpeed = slowSpeed; break;
            case MovementStage.Medio: targetMaxSpeed = mediumSpeed; break;
            case MovementStage.GalopeRapido: targetMaxSpeed = fastSpeed; break;
        }
    }

    /// <summary>
    /// Modifica la velocidad base del jugador desde el sistema de fases lunares
    /// (por ejemplo, aumentando la velocidad en Luna Llena) sin perder los valores originales.
    /// </summary>
    public void AplicarMultiplicadorVelocidadLunar(float multiplicador)
    {
        multiplicadorVelocidadLunar = Mathf.Max(0.2f, multiplicador);
        slowSpeed = slowSpeedBase * multiplicadorVelocidadLunar;
        mediumSpeed = mediumSpeedBase * multiplicadorVelocidadLunar;
        fastSpeed = fastSpeedBase * multiplicadorVelocidadLunar;

        if (!trucoVelocidadMaximaInfinita)
        {
            switch (currentStage)
            {
                case MovementStage.Detenido: targetMaxSpeed = 0f; break;
                case MovementStage.Lento: targetMaxSpeed = slowSpeed; break;
                case MovementStage.Medio: targetMaxSpeed = mediumSpeed; break;
                case MovementStage.GalopeRapido: targetMaxSpeed = fastSpeed; break;
            }
        }
    }

    // =========================================================================
    // VISUALIZACION EN EL EDITOR (GIZMOS)
    // =========================================================================

    private void OnDrawGizmos()
    {
        AutoFindReferences();

        if (carrozaTransform != null)
        {
            Gizmos.color = isDrifting ? Color.red : Color.green;
            Vector3 start = (hitchPoint != null) ? hitchPoint.position : transform.position;
            Gizmos.DrawLine(start, carrozaTransform.position);
            Gizmos.DrawWireSphere(carrozaTransform.position, 0.35f);
        }

        Gizmos.color = enContactoConSuelo ? Color.cyan : Color.red;
        Gizmos.DrawLine(transform.position + Vector3.up * 6.0f, transform.position + Vector3.down * distanciaRaycastSuelo);
    }
}