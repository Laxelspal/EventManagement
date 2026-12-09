import {
  useId,
  type InputHTMLAttributes,
  type Ref,
  type SelectHTMLAttributes,
  type TextareaHTMLAttributes,
} from 'react'
import { CONTROL_BASE_CLASS } from './controlClasses'

interface BaseFieldProps {
  label: string
  error?: string
  hint?: string
}

export interface InputFieldProps
  extends BaseFieldProps,
    InputHTMLAttributes<HTMLInputElement> {
  ref?: Ref<HTMLInputElement>
}

export function InputField({
  label,
  error,
  hint,
  id,
  required,
  className = '',
  ...rest
}: InputFieldProps) {
  const generatedId = useId()
  const fieldId = id ?? generatedId

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={fieldId} className="text-[13px] font-medium text-slate-900">
        {label}
        {required && <span className="ml-0.5 text-red-600">*</span>}
      </label>
      <input
        id={fieldId}
        required={required}
        className={`${CONTROL_BASE_CLASS} ${error ? 'border-red-600' : ''} ${className}`}
        aria-invalid={Boolean(error)}
        {...rest}
      />
      {error && <span className="text-xs text-red-600">{error}</span>}
      {!error && hint && <span className="text-xs text-slate-500">{hint}</span>}
    </div>
  )
}

export interface SelectOption {
  value: string
  label: string
}

export interface SelectFieldProps
  extends BaseFieldProps,
    SelectHTMLAttributes<HTMLSelectElement> {
  options: SelectOption[]
  placeholder?: string
}

export function SelectField({
  label,
  error,
  hint,
  id,
  required,
  options,
  placeholder,
  className = '',
  ...rest
}: SelectFieldProps) {
  const generatedId = useId()
  const fieldId = id ?? generatedId

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={fieldId} className="text-[13px] font-medium text-slate-900">
        {label}
        {required && <span className="ml-0.5 text-red-600">*</span>}
      </label>
      <select
        id={fieldId}
        required={required}
        className={`${CONTROL_BASE_CLASS} ${error ? 'border-red-600' : ''} ${className}`}
        aria-invalid={Boolean(error)}
        {...rest}
      >
        {placeholder && <option value="">{placeholder}</option>}
        {options.map((opt) => (
          <option key={opt.value} value={opt.value}>
            {opt.label}
          </option>
        ))}
      </select>
      {error && <span className="text-xs text-red-600">{error}</span>}
      {!error && hint && <span className="text-xs text-slate-500">{hint}</span>}
    </div>
  )
}

export interface TextareaFieldProps
  extends BaseFieldProps,
    TextareaHTMLAttributes<HTMLTextAreaElement> {}

export function TextareaField({
  label,
  error,
  hint,
  id,
  required,
  className = '',
  ...rest
}: TextareaFieldProps) {
  const generatedId = useId()
  const fieldId = id ?? generatedId

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={fieldId} className="text-[13px] font-medium text-slate-900">
        {label}
        {required && <span className="ml-0.5 text-red-600">*</span>}
      </label>
      <textarea
        id={fieldId}
        required={required}
        className={`${CONTROL_BASE_CLASS} ${error ? 'border-red-600' : ''} ${className}`}
        aria-invalid={Boolean(error)}
        {...rest}
      />
      {error && <span className="text-xs text-red-600">{error}</span>}
      {!error && hint && <span className="text-xs text-slate-500">{hint}</span>}
    </div>
  )
}
