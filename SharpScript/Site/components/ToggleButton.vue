<template>
    <button :class="{ accent: model }" type="button" :aria-pressed="model" @click="onclick">
        <slot></slot>
    </button>
</template>

<script lang="ts" setup>
    const model = defineModel<boolean>({ default: false });
    function onclick() {
        model.value = !model.value;
    }
</script>