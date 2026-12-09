// Eleccion de fondos del PDF, en general y hoja por hoja (Pages/Shared/_PdfModal.cshtml).
// Lo elegido se recuerda por pedido en el navegador, asi al reimprimir sale igual.
(function () {
    "use strict";

    const NOMBRES = {
        e: ["Espacio", "Dinosaurios", "Fútbol", "Autos", "Súper héroe"],
        a: ["Mariposas", "Arcoíris", "Corazones", "Estrellas", "Princesa"]
    };
    const GRUPO = { e: "nene", a: "nena" };
    const urlFondo = (g, f) => App.url(`fondos/${GRUPO[g]}-${f}.svg`);
    const $id = id => document.getElementById(id);

    let pedido = null;   // { id, alumnos, nombre }
    let st = null;       // { nenes: "" | number, fondo: { e, a }, hojas: [ {g, f} | null ], resumen }
    let opciones = {};
    let editando = 0;    // numero de hoja abierta en el editor (0 = ninguna)

    const claveEstado = id => "pdfHojas:" + id;
    function leerEstado(id, alumnos, nenesPedido) {
        let s = null;
        try { s = JSON.parse(localStorage.getItem(claveEstado(id)) || "null"); } catch { }
        if (!s || typeof s !== "object") s = { nenes: nenesPedido ?? "", fondo: { e: 0, a: 0 }, hojas: [], resumen: true };
        s.fondo = s.fondo || { e: 0, a: 0 };
        s.hojas = Array.isArray(s.hojas) ? s.hojas.slice(0, alumnos) : [];
        if (s.nenes !== "" && (s.nenes == null || +s.nenes < 0 || +s.nenes > alumnos)) s.nenes = nenesPedido ?? "";
        if (typeof s.resumen !== "boolean") s.resumen = true;
        return s;
    }
    function guardarEstado() {
        try { localStorage.setItem(claveEstado(pedido.id), JSON.stringify(st)); } catch { }
    }

    /** Hoja por hoja: [{ n, g: "e"|"a", f: 1..5, cambiada }] */
    function calcular(s, total) {
        const r = [];
        const pos = { e: 0, a: 0 };
        for (let n = 1; n <= total; n++) {
            const auto = s.nenes === "" || s.nenes == null ? (n % 2 === 1 ? "e" : "a") : (n <= +s.nenes ? "e" : "a");
            const ov = s.hojas[n - 1] || null;
            const g = ov && ov.g ? ov.g : auto;
            const f = ov && ov.f ? ov.f : (s.fondo[g] || (pos[g] % 5 + 1));
            pos[g]++;
            r.push({ n, g, f, cambiada: !!(ov && (ov.g || ov.f)) });
        }
        return r;
    }
    const textoHojas = hojas => hojas.map(h => h.g + h.f).join(",");

    // ---------- Pintar ----------
    function renderReparto(hojas) {
        const nenes = hojas.filter(h => h.g === "e").length;
        const inp = $id("pdfNenes");
        if (document.activeElement !== inp) inp.value = st.nenes === "" ? "" : st.nenes;
        const manual = hojas.some(h => h.cambiada);
        $id("pdfReparto").innerHTML = `<span class="pill-nene"><i class="fa-solid fa-person mr-1"></i>${nenes} ${nenes === 1 ? "nene" : "nenes"}</span>
            <span class="pill-nena"><i class="fa-solid fa-person-dress mr-1"></i>${pedido.alumnos - nenes} ${pedido.alumnos - nenes === 1 ? "nena" : "nenas"}</span>
            ${st.nenes === "" && !manual ? '<div class="form-hint">Sin indicar: las hojas se alternan nene / nena.</div>' : ""}`;
    }
    function renderFondosGrupo() {
        document.querySelectorAll('#modalPdf .fondos[data-grupo]').forEach(cont => {
            const g = cont.dataset.grupo === "nene" ? "e" : "a";
            const sel = st.fondo[g] || 0;
            cont.innerHTML = `<button type="button" class="fondo ${sel === 0 ? "sel" : ""}" data-fondo="0" data-g="${g}" aria-pressed="${sel === 0}">
                    <span class="mix"><img src="${urlFondo(g, 1)}" alt=""><img src="${urlFondo(g, 2)}" alt=""><img src="${urlFondo(g, 3)}" alt=""><img src="${urlFondo(g, 4)}" alt=""></span>Variados</button>` +
                NOMBRES[g].map((nombre, i) => `<button type="button" class="fondo ${sel === i + 1 ? "sel" : ""}" data-fondo="${i + 1}" data-g="${g}" aria-pressed="${sel === i + 1}">
                    <img src="${urlFondo(g, i + 1)}" alt="" loading="lazy">${nombre}</button>`).join("");
        });
    }
    function renderHojas(hojas) {
        $id("pdfCantHojas").textContent = `(${hojas.length})`;
        $id("pdfHojas").innerHTML = hojas.map(h => `
            <button type="button" class="hoja ${h.g === "e" ? "es-nene" : "es-nena"} ${h.cambiada ? "cambiada" : ""}" data-hoja="${h.n}"
                    aria-label="Hoja ${h.n}: ${h.g === "e" ? "nene" : "nena"}, ${NOMBRES[h.g][h.f - 1]}. Tocá para cambiar.">
                <img src="${urlFondo(h.g, h.f)}" alt="" loading="lazy">
                <span class="hoja-num">N° ${h.n}</span>
                ${h.cambiada ? '<span class="hoja-edit"><i class="fa-solid fa-pen"></i></span>' : ""}
                <span class="hoja-pie"><i class="fa-solid ${h.g === "e" ? "fa-person" : "fa-person-dress"} mr-1"></i>${NOMBRES[h.g][h.f - 1]}</span>
            </button>`).join("");
        $id("pdfRestablecer").disabled = !hojas.some(h => h.cambiada);
    }
    function render() {
        const hojas = calcular(st, pedido.alumnos);
        renderReparto(hojas);
        renderFondosGrupo();
        renderHojas(hojas);
        if (editando) renderEditor(hojas);
        $id("pdfResumen").checked = st.resumen;
        guardarEstado();
    }

    // ---------- Editor de una hoja ----------
    function renderEditor(hojas) {
        const h = (hojas || calcular(st, pedido.alumnos))[editando - 1];
        $id("hojaEditorTitulo").textContent = `Hoja N° ${h.n} de ${pedido.alumnos}`;
        document.querySelectorAll("[data-hoja-g]").forEach(b => {
            b.classList.toggle("active", b.dataset.hojaG === h.g);
            b.setAttribute("aria-pressed", String(b.dataset.hojaG === h.g));
        });
        $id("hojaEditorFondos").innerHTML = NOMBRES[h.g].map((nombre, i) =>
            `<button type="button" class="fondo ${h.f === i + 1 ? "sel" : ""}" data-hoja-f="${i + 1}" aria-pressed="${h.f === i + 1}">
                <img src="${urlFondo(h.g, i + 1)}" alt="">${nombre}</button>`).join("");
        document.querySelector('[data-hoja-ir="-1"]').disabled = editando <= 1;
        document.querySelector('[data-hoja-ir="1"]').disabled = editando >= pedido.alumnos;
    }
    function abrirEditor(n) {
        editando = n;
        renderEditor();
        const ed = $id("hojaEditor");
        ed.classList.add("show");
        ed.setAttribute("aria-hidden", "false");
        $id("hojaEditorListo").focus({ preventScroll: true });
    }
    function cerrarEditor() {
        const n = editando;
        editando = 0;
        const ed = $id("hojaEditor");
        ed.classList.remove("show");
        ed.setAttribute("aria-hidden", "true");
        const b = document.querySelector(`[data-hoja="${n}"]`);
        if (b) b.focus({ preventScroll: true });
    }
    function cambiarHoja(n, cambio) {
        const actual = calcular(st, pedido.alumnos)[n - 1];
        const ov = Object.assign({}, st.hojas[n - 1] || {});
        if (cambio.g) { ov.g = cambio.g; if (!ov.f) ov.f = actual.f; }
        if (cambio.f) { ov.f = cambio.f; if (!ov.g) ov.g = actual.g; }
        while (st.hojas.length < n - 1) st.hojas.push(null);
        st.hojas[n - 1] = ov;
        render();
    }

    // ---------- URL del PDF ----------
    function url(descargar, alumno) {
        const hojas = calcular(st, pedido.alumnos);
        const q = new URLSearchParams({ hojas: textoHojas(hojas), resumen: st.resumen, descargar: !!descargar });
        if (st.nenes !== "") q.set("nenes", st.nenes);
        if (alumno) q.set("alumno", alumno);
        return App.url(`api/pedidos/${pedido.id}/pdf?${q}`);
    }

    // ---------- Eventos ----------
    function conectar() {
        const modal = $id("modalPdf");
        if (!modal || modal.dataset.listo) return;
        modal.dataset.listo = "1";
        if (window.Pedido) Pedido.modalConAtras("#modalPdf");

        $id("pdfNenes").addEventListener("input", ev => {
            const v = ev.target.value.trim();
            if (v === "") st.nenes = "";
            else {
                const n = parseInt(v, 10);
                if (!(n >= 0 && n <= pedido.alumnos)) {
                    $id("pdfReparto").innerHTML = `<span class="text-danger fw-600">Tiene que ser un número entre 0 y ${pedido.alumnos}.</span>`;
                    return;
                }
                st.nenes = n;
            }
            st.hojas.forEach(o => { if (o) delete o.g; });   // el total manda sobre lo elegido una por una
            render();
        });
        $id("pdfResumen").addEventListener("change", ev => { st.resumen = ev.target.checked; guardarEstado(); });
        $id("pdfRestablecer").addEventListener("click", () => { st.hojas = []; render(); App.toast("Se deshicieron los cambios hoja por hoja", "info"); });

        modal.addEventListener("click", ev => {
            const t = ev.target.closest("[data-nenes-delta],[data-fondo],[data-hoja],[data-hoja-g],[data-hoja-f],[data-hoja-ir]");
            if (t && t.hasAttribute("data-nenes-delta")) {
                const base = st.nenes === "" ? Math.ceil(pedido.alumnos / 2) : +st.nenes;
                st.nenes = Math.max(0, Math.min(pedido.alumnos, base + (st.nenes === "" ? 0 : +t.dataset.nenesDelta)));
                st.hojas.forEach(o => { if (o) delete o.g; });
                render();
            } else if (t && t.hasAttribute("data-fondo")) {
                const g = t.dataset.g;
                // Elegir el dibujo del grupo pisa los elegidos uno por uno en ese grupo.
                calcular(st, pedido.alumnos).forEach(h => {
                    const o = st.hojas[h.n - 1];
                    if (o && h.g === g) delete o.f;
                });
                st.fondo[g] = +t.dataset.fondo;
                render();
            } else if (t && t.hasAttribute("data-hoja")) {
                abrirEditor(+t.dataset.hoja);
            } else if (t && t.dataset.hojaG) {
                cambiarHoja(editando, { g: t.dataset.hojaG });
            } else if (t && t.dataset.hojaF) {
                cambiarHoja(editando, { f: +t.dataset.hojaF });
            } else if (t && t.dataset.hojaIr) {
                editando = Math.max(1, Math.min(pedido.alumnos, editando + +t.dataset.hojaIr));
                renderEditor();
            }
        });
        $id("hojaEditorListo").addEventListener("click", cerrarEditor);
        $id("hojaEditor").addEventListener("click", ev => { if (ev.target.id === "hojaEditor") cerrarEditor(); });
        $(modal).on("hidden.bs.modal", () => { if (editando) cerrarEditor(); if (opciones.alCerrar) opciones.alCerrar(); });

        $id("pdfVer").addEventListener("click", () => window.open(url(false), "_blank"));
        $id("pdfDescargar").addEventListener("click", () => {
            App.descargar(url(true));
            if (opciones.alDescargar) { opciones.alDescargar(); return; }
            App.toast("Generando el PDF...", "info");
            $("#modalPdf").modal("hide");
        });
        $id("pdfDespues").addEventListener("click", () => { if (opciones.alDespues) opciones.alDespues(); else $("#modalPdf").modal("hide"); });
    }

    function preparar(id, alumnos, nenes, nombre) {
        const nenesPedido = nenes === "" || nenes === null || nenes === undefined ? "" : +nenes;
        pedido = { id: +id, alumnos: +alumnos, nombre: nombre || "" };
        st = leerEstado(pedido.id, pedido.alumnos, nenesPedido);
    }

    window.PdfFondos = {
        /**
         * Abre la ventana. opts: { id, alumnos, nenes, nombre, titulo, intro, alDescargar, alDespues, alCerrar }
         */
        abrir(opts) {
            conectar();
            opciones = opts || {};
            preparar(opts.id, opts.alumnos, opts.nenes, opts.nombre);
            editando = 0;
            $id("pdfTitulo").innerHTML = `<i class="fa-solid fa-file-pdf mr-2" style="color:#dc2626"></i>${App.escape(opts.titulo || "Imprimir las hojas")}`;
            $id("pdfSub").textContent = pedido.nombre;
            $id("pdfIntro").classList.toggle("d-none", !opts.intro);
            $id("pdfIntro").innerHTML = opts.intro || "";
            $id("pdfDespues").classList.toggle("d-none", !opts.alDespues);
            render();
            $("#modalPdf").modal("show");
        },
        /** URL del PDF de un solo alumno con los fondos que se eligieron para ese pedido. */
        urlAlumno(id, numero, alumnos, nenes) {
            preparar(id, alumnos, nenes, "");
            return url(false, numero);
        },
        /** Nene ("e") o nena ("a") para un alumno segun lo elegido. */
        grupoAlumno(id, numero, alumnos, nenes) {
            preparar(id, alumnos, nenes, "");
            return calcular(st, pedido.alumnos)[numero - 1].g;
        },
        /** Dibujo de cada hoja ("e3,a1,...") segun lo elegido para ese pedido. */
        hojas(id, alumnos, nenes) {
            preparar(id, alumnos, nenes, "");
            return textoHojas(calcular(st, pedido.alumnos));
        },
        /** Al confirmar un pedido con otra cantidad de nenes se olvidan las elecciones viejas. */
        olvidar(id) { try { localStorage.removeItem(claveEstado(id)); } catch { } }
    };
})();
