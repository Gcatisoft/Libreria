// Armado de pedidos: carrito persistente, preferencias de lectura, zoom de fotos,
// tarjetas de articulos y paginacion. Lo usan Listas/Create y la ficha /producto/{id}.
(function () {
    "use strict";

    const e = App.escape;
    const SIN_IMG = App.url("image/producto-sin-imagen.jpg");

    function leerJSON(clave) {
        try { return JSON.parse(localStorage.getItem(clave) || "null"); } catch { return null; }
    }
    function escribirJSON(clave, valor) {
        try { localStorage.setItem(clave, JSON.stringify(valor)); return true; } catch { return false; }
    }

    // ---------- Carrito ----------
    // Se guarda en el navegador (localStorage) por usuario y por pedido: "nuevo" o el numero
    // del pedido que se edita. Sobrevive a recargas, a cerrar el navegador y a ir a la ficha
    // de un producto. Solo se vacia si la docente lo pide (con "Deshacer") o al confirmar el
    // pedido, y en ese caso queda una copia de respaldo que se puede recuperar.
    class Carrito {
        constructor(usuario, pedidoId) {
            this.clave = `borradorPedido:${pedidoId || "nuevo"}:${usuario}`;
            this.claveRespaldo = `respaldoCarrito:${usuario}`;
            this.oyentes = [];
            this.cargar();
            window.addEventListener("storage", ev => {
                if (ev.key === this.clave) { this.cargar(); this.avisar("otraPestana"); }
            });
            // Al volver con el boton "atras" desde la ficha del producto.
            window.addEventListener("pageshow", ev => {
                if (ev.persisted) { this.cargar(); this.avisar("volver"); }
            });
        }
        cargar() {
            const raw = leerJSON(this.clave);
            this.existia = !!raw;
            this.items = new Map(Object.entries((raw && raw.items) || {}).filter(([, n]) => n > 0));
            this.datos = (raw && raw.datos) || {};
        }
        guardar() {
            const ok = escribirJSON(this.clave, { items: Object.fromEntries(this.items), datos: this.datos, t: Date.now() });
            if (!ok && !this.avisoEspacio) {
                this.avisoEspacio = true;
                App.toast("El navegador no deja guardar el pedido. Si cerrás la página se puede perder.", "warning");
            }
        }
        alCambiar(fn) { this.oyentes.push(fn); }
        avisar(motivo) { this.oyentes.forEach(fn => fn(motivo)); }
        get(c) { return this.items.get(c) || 0; }
        set(c, n) {
            n = Math.max(0, Math.min(9999, parseInt(n, 10) || 0));
            if (n === 0) this.items.delete(c); else this.items.set(c, n);
            this.guardar();
            return n;
        }
        get size() { return this.items.size; }
        unidades() { let u = 0; this.items.forEach(n => u += n); return u; }
        /** Vacia el carrito y devuelve lo que tenia, para poder deshacer. */
        vaciar() {
            const antes = new Map(this.items);
            this.items.clear();
            this.guardar();
            return antes;
        }
        restaurar(items) { this.items = new Map(items); this.guardar(); }
        /** Copia de seguridad (por ejemplo, antes de confirmar o de reemplazar el carrito). */
        respaldar() {
            if (this.items.size) escribirJSON(this.claveRespaldo, { items: Object.fromEntries(this.items), datos: this.datos, t: Date.now() });
        }
        respaldo() {
            const r = leerJSON(this.claveRespaldo);
            return r && r.items && Object.keys(r.items).length ? r : null;
        }
    }

    // ---------- Preferencias (letra grande, vista) ----------
    const Prefs = {
        get(k, def) { const v = leerJSON("pref:" + k); return v === null ? def : v; },
        set(k, v) { escribirJSON("pref:" + k, v); }
    };
    function aplicarLetra() {
        document.documentElement.classList.toggle("txt-lg", !!Prefs.get("textoGrande", false));
    }

    // ---------- Boton "atras" del celular cierra la capa abierta ----------
    // Mucha gente (sobre todo mayor) usa "atras" para cerrar ventanas: sin esto se iria de la pagina.
    function conHistorial(cerrar) {
        let activo = true;
        history.pushState({ capa: Date.now() }, "");
        const onPop = () => {
            if (!activo) return;
            activo = false;
            window.removeEventListener("popstate", onPop);
            cerrar();
        };
        window.addEventListener("popstate", onPop);
        return () => {
            if (!activo) return;
            activo = false;
            window.removeEventListener("popstate", onPop);
            history.back();
        };
    }
    function modalConAtras(sel) {
        let salir = null;
        $(sel).on("shown.bs.modal", () => {
            salir = conHistorial(() => { salir = null; $(sel).modal("hide"); });
        });
        $(sel).on("hide.bs.modal", () => {
            if (salir) { const s = salir; salir = null; s(); }
        });
    }

    // ---------- Zoom de imagen (pellizcar, doble toque, rueda, botones) ----------
    function zoom(src, titulo) {
        if (!src || src === SIN_IMG) return;
        const ov = document.createElement("div");
        ov.className = "zoom-ov";
        ov.setAttribute("role", "dialog");
        ov.setAttribute("aria-label", "Imagen ampliada");
        ov.innerHTML = `
            <div class="zoom-top">
                <span class="zoom-title">${e(titulo || "")}</span>
                <button type="button" class="zoom-btn" data-z="cerrar" aria-label="Cerrar"><i class="fa-solid fa-xmark"></i></button>
            </div>
            <div class="zoom-stage"><img src="${e(src)}" alt="${e(titulo || "")}" draggable="false"></div>
            <div class="zoom-bar">
                <button type="button" class="zoom-btn" data-z="menos" aria-label="Alejar"><i class="fa-solid fa-minus"></i></button>
                <span class="zoom-hint"><span class="d-none d-sm-inline">Rueda del mouse o doble clic para acercar</span><span class="d-sm-none">Pellizcá o tocá dos veces para acercar</span></span>
                <button type="button" class="zoom-btn" data-z="mas" aria-label="Acercar"><i class="fa-solid fa-plus"></i></button>
            </div>`;
        document.body.appendChild(ov);
        const overflowPrevio = document.body.style.overflow;
        document.body.style.overflow = "hidden";
        requestAnimationFrame(() => ov.classList.add("show"));

        const stage = ov.querySelector(".zoom-stage");
        const img = ov.querySelector("img");
        let s = 1, x = 0, y = 0;
        const MAX = 5;

        function aplicar(animar) {
            img.style.transition = animar ? "transform .2s ease" : "none";
            img.style.transform = `translate(${x}px, ${y}px) scale(${s})`;
            ov.classList.toggle("zoomed", s > 1.01);
        }
        function limitar() {
            const r = stage.getBoundingClientRect();
            const mx = Math.max(0, (img.offsetWidth * s - r.width) / 2);
            const my = Math.max(0, (img.offsetHeight * s - r.height) / 2);
            x = Math.min(mx, Math.max(-mx, x));
            y = Math.min(my, Math.max(-my, y));
        }
        // Acerca manteniendo quieto el punto (cx, cy), medido desde el centro del area.
        function zoomA(ns, cx, cy) {
            ns = Math.min(MAX, Math.max(1, ns));
            x = cx - (cx - x) * ns / s;
            y = cy - (cy - y) * ns / s;
            s = ns;
            if (s === 1) { x = 0; y = 0; }
            limitar();
        }
        function relativo(cx, cy) {
            const r = stage.getBoundingClientRect();
            return [cx - (r.left + r.width / 2), cy - (r.top + r.height / 2)];
        }

        const punteros = new Map();
        let distAnt = 0, medioAnt = null, ultimoToque = 0, movio = false;
        stage.addEventListener("pointerdown", ev => {
            stage.setPointerCapture(ev.pointerId);
            punteros.set(ev.pointerId, [ev.clientX, ev.clientY]);
            movio = false;
            if (punteros.size === 2) {
                const [a, b] = [...punteros.values()];
                distAnt = Math.hypot(a[0] - b[0], a[1] - b[1]);
                medioAnt = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2];
            }
        });
        stage.addEventListener("pointermove", ev => {
            if (!punteros.has(ev.pointerId)) return;
            const prev = punteros.get(ev.pointerId);
            punteros.set(ev.pointerId, [ev.clientX, ev.clientY]);
            if (Math.abs(ev.clientX - prev[0]) + Math.abs(ev.clientY - prev[1]) > 2) movio = true;
            if (punteros.size === 2) {
                const [a, b] = [...punteros.values()];
                const d = Math.hypot(a[0] - b[0], a[1] - b[1]);
                const medio = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2];
                x += medio[0] - medioAnt[0];
                y += medio[1] - medioAnt[1];
                const [cx, cy] = relativo(medio[0], medio[1]);
                if (distAnt > 0) zoomA(s * d / distAnt, cx, cy);
                distAnt = d; medioAnt = medio;
                aplicar(false);
            } else if (punteros.size === 1 && s > 1) {
                x += ev.clientX - prev[0];
                y += ev.clientY - prev[1];
                limitar();
                aplicar(false);
            }
        });
        const soltar = ev => {
            if (!punteros.has(ev.pointerId)) return;
            punteros.delete(ev.pointerId);
            if (punteros.size === 1) {
                // Queda un dedo: sigue arrastrando desde su posicion actual.
                distAnt = 0;
            }
            if (punteros.size === 0 && !movio && ev.type === "pointerup") {
                const ahora = Date.now();
                if (ahora - ultimoToque < 320) {
                    const [cx, cy] = relativo(ev.clientX, ev.clientY);
                    if (s > 1.01) zoomA(1, 0, 0); else zoomA(2.5, cx, cy);
                    aplicar(true);
                    ultimoToque = 0;
                } else {
                    ultimoToque = ahora;
                }
            }
        };
        stage.addEventListener("pointerup", soltar);
        stage.addEventListener("pointercancel", soltar);
        stage.addEventListener("wheel", ev => {
            ev.preventDefault();
            const [cx, cy] = relativo(ev.clientX, ev.clientY);
            zoomA(s * (ev.deltaY < 0 ? 1.25 : 0.8), cx, cy);
            aplicar(true);
        }, { passive: false });

        let cerrado = false;
        function quitar() {
            if (cerrado) return;
            cerrado = true;
            document.removeEventListener("keydown", teclas);
            document.body.style.overflow = overflowPrevio;
            ov.classList.remove("show");
            setTimeout(() => ov.remove(), 200);
        }
        const salir = conHistorial(quitar);
        function teclas(ev) {
            if (ev.key === "Escape") { salir(); quitar(); }
            else if (ev.key === "+" || ev.key === "=") { zoomA(s * 1.5, 0, 0); aplicar(true); }
            else if (ev.key === "-") { zoomA(s / 1.5, 0, 0); aplicar(true); }
        }
        document.addEventListener("keydown", teclas);
        ov.addEventListener("click", ev => {
            const b = ev.target.closest("[data-z]");
            if (!b) return;
            if (b.dataset.z === "cerrar") { salir(); quitar(); }
            else if (b.dataset.z === "mas") { zoomA(s * 1.6, 0, 0); aplicar(true); }
            else if (b.dataset.z === "menos") { zoomA(s / 1.6, 0, 0); aplicar(true); }
        });
        ov.querySelector('[data-z="cerrar"]').focus();
    }

    // ---------- Tarjetas de articulos ----------
    function urlProducto(a, pedidoId) {
        return App.url("producto/" + a.i + (pedidoId ? "?pedido=" + pedidoId : ""));
    }
    function controlCantidad(a, n, grande) {
        if (!(a.p > 0)) return `<button type="button" class="btn btn-light-x btn-block" disabled>Sin precio</button>`;
        if (n === 0) return `<button type="button" class="btn btn-brand btn-block btn-add" data-add="${e(a.c)}"><i class="fa-solid fa-plus mr-1"></i> Agregar</button>`;
        return `<div class="qty ${grande ? "qty-lg" : ""} w-100 justify-content-between">
                    <button type="button" data-menos="${e(a.c)}" aria-label="Quitar uno de ${e(a.n)}"><i class="fa-solid ${n === 1 ? "fa-trash" : "fa-minus"}"></i></button>
                    <input type="number" min="0" inputmode="numeric" value="${n}" data-cant="${e(a.c)}" aria-label="Cantidad de ${e(a.n)}">
                    <button type="button" data-mas="${e(a.c)}" aria-label="Agregar uno de ${e(a.n)}"><i class="fa-solid fa-plus"></i></button>
                </div>`;
    }
    /**
     * Atajos "1 x niño" / "2 x niño": la cantidad total sale de los alumnos del grupo.
     * alumnos = 0 si todavia no se sabe (al tocar, la pagina lo pregunta).
     */
    function atajosPorAlumno(a, n, alumnos) {
        if (!(a.p > 0) || alumnos == null) return "";
        return `<div class="por-alumno" role="group" aria-label="Cantidad por alumno">${[1, 2].map(k => {
            const total = alumnos * k, activo = alumnos > 0 && n === total;
            return `<button type="button" class="${activo ? "activo" : ""}" data-por-alumno="${k}" data-codigo="${e(a.c)}" aria-pressed="${activo}"
                title="${alumnos ? `${k} por alumno: ${total} en total` : `${k} por alumno (te preguntamos cuántos alumnos son)`}">
                ${activo ? '<i class="fa-solid fa-check"></i>' : '<i class="fa-solid fa-children"></i>'} ${k} x niño${alumnos ? `<small>${total}</small>` : ""}</button>`;
        }).join("")}</div>`;
    }
    /** Pregunta cuántos alumnos tiene el grupo. Devuelve el número, o 0 si cancela. */
    async function pedirAlumnos(actual) {
        const r = await Swal.fire({
            title: "¿Cuántos alumnos son?",
            html: '<p class="small text-muted mb-0">Con este número calculamos las cantidades "x niño". Queda guardado en tu pedido y lo podés cambiar cuando quieras.</p>',
            input: "number", inputValue: actual || "",
            inputAttributes: { min: 1, max: 500, step: 1, inputmode: "numeric", placeholder: "Ej: 25" },
            showCancelButton: true, confirmButtonText: "Guardar", cancelButtonText: "Cancelar", reverseButtons: true,
            inputValidator: v => (Number.isInteger(+v) && +v >= 1 && +v <= 500) ? null : "Escribí un número entre 1 y 500"
        });
        return r.isConfirmed ? +r.value : 0;
    }
    function tarjeta(a, n, { pedidoId = 0, vista = "grilla", alumnos = null } = {}) {
        const img = a.img ? e(a.img) : SIN_IMG;
        const url = urlProducto(a, pedidoId);
        const precio = a.p > 0 ? App.money(a.p) : '<span class="text-muted small">Consultar precio</span>';
        const lupa = a.img ? `<button type="button" class="zoom-chip" data-zoom="${img}" data-titulo="${e(a.n)}" aria-label="Ampliar foto de ${e(a.n)}"><i class="fa-solid fa-magnifying-glass-plus"></i></button>` : "";
        if (vista === "lista") {
            return `<div class="product-row ${n ? "in-cart" : ""}" data-card="${e(a.c)}">
                <a class="pr-img" href="${url}" aria-label="Ver ${e(a.n)}"><img loading="lazy" src="${img}" data-fallback alt=""></a>
                <div class="pr-info">
                    <a class="pr-name" href="${url}">${e(a.n)}</a>
                    <div class="pr-meta">Cód. ${e(a.c)}${n ? ` · <b class="text-brand">${n} en el pedido</b>` : ""}</div>
                    <div class="pr-price">${precio}</div>
                </div>
                <div class="pr-action">${controlCantidad(a, n, true)}${atajosPorAlumno(a, n, alumnos)}</div>
            </div>`;
        }
        return `<div class="product ${n ? "in-cart" : ""}" data-card="${e(a.c)}">
            ${n ? `<span class="in-cart-badge"><i class="fa-solid fa-check mr-1"></i>${n} en el pedido</span>` : ""}
            <a class="img-wrap" href="${url}" aria-label="Ver ${e(a.n)}"><img loading="lazy" src="${img}" data-fallback alt=""></a>
            ${lupa}
            <div class="body">
                <a class="name text-truncate-2" href="${url}" title="${e(a.n)}">${e(a.n)}</a>
                <div class="code">Cód. ${e(a.c)}</div>
                <div class="price mt-auto">${precio}</div>
                ${controlCantidad(a, n, false)}
                ${atajosPorAlumno(a, n, alumnos)}
            </div>
        </div>`;
    }

    // ---------- Paginacion ----------
    /** Numeros a mostrar: 1 … 4 5 6 … 20 */
    function paginas(actual, total) {
        const r = [];
        const add = p => { if (!r.includes(p)) r.push(p); };
        add(1);
        for (let p = actual - 1; p <= actual + 1; p++) if (p > 1 && p < total) add(p);
        if (total > 1) add(total);
        const conPuntos = [];
        r.sort((a, b) => a - b).forEach((p, i) => {
            if (i && p - r[i - 1] > 1) conPuntos.push("…");
            conPuntos.push(p);
        });
        return conPuntos;
    }
    function paginador(actual, total, desde, hasta, cantidad) {
        if (total <= 1) return cantidad ? `<div class="pager-x"><span class="pager-info">${cantidad === 1 ? "1 artículo" : "Los " + App.num(cantidad) + " artículos"}</span></div>` : "";
        const nums = paginas(actual, total).map(p => p === "…"
            ? `<span class="pg-dots">…</span>`
            : `<button type="button" class="pg ${p === actual ? "active" : ""}" data-pag="${p}" ${p === actual ? 'aria-current="page"' : ""} aria-label="Página ${p}">${p}</button>`).join("");
        const opciones = Array.from({ length: total }, (_, i) => `<option value="${i + 1}" ${i + 1 === actual ? "selected" : ""}>Página ${i + 1} de ${total}</option>`).join("");
        return `<div class="pager-x">
            <span class="pager-info">Mostrando <b>${App.num(desde)}–${App.num(hasta)}</b> de ${App.num(cantidad)}</span>
            <div class="pager-ctrl">
                <button type="button" class="pg pg-nav" data-pag="${actual - 1}" ${actual === 1 ? "disabled" : ""} aria-label="Página anterior"><i class="fa-solid fa-chevron-left"></i><span>Anterior</span></button>
                <span class="pg-nums d-none d-md-flex">${nums}</span>
                <select class="custom-select pg-select d-md-none" data-pag-select aria-label="Ir a la página">${opciones}</select>
                <button type="button" class="pg pg-nav" data-pag="${actual + 1}" ${actual === total ? "disabled" : ""} aria-label="Página siguiente"><span>Siguiente</span><i class="fa-solid fa-chevron-right"></i></button>
            </div>
        </div>`;
    }

    window.Pedido = { Carrito, Prefs, aplicarLetra, conHistorial, modalConAtras, zoom, tarjeta, controlCantidad, urlProducto, paginador, pedirAlumnos, SIN_IMG };

    // Lupa de cualquier tarjeta o foto marcada con data-zoom.
    document.addEventListener("click", ev => {
        const z = ev.target.closest("[data-zoom]");
        if (!z) return;
        ev.preventDefault();
        zoom(z.dataset.zoom, z.dataset.titulo);
    });
    // Boton "letra grande".
    document.addEventListener("click", ev => {
        const b = ev.target.closest("[data-letra]");
        if (!b) return;
        Prefs.set("textoGrande", !Prefs.get("textoGrande", false));
        aplicarLetra();
        document.querySelectorAll("[data-letra]").forEach(x => x.setAttribute("aria-pressed", String(!!Prefs.get("textoGrande", false))));
        App.toast(Prefs.get("textoGrande", false) ? "Letra grande activada" : "Letra normal", "info");
    });
    aplicarLetra();
})();
